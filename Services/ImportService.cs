using System.ComponentModel.DataAnnotations;
using System.Text;
using CondoCare.Models;
using CondoCare.ViewModels.Admin;
using Microsoft.EntityFrameworkCore;

namespace CondoCare.Services;

// AF-3: batch import of units and residents from a CSV or text file.
// Our own parser (quoted fields, comma / tab / pipe delimiters) with row-by-row validation
// using the same rules as UnitVM and UserVM, duplicate detection, and a downloadable error report.
//
// Columns: Block, Floor, UnitNo, ResidentName, Email, Phone, ResidentType
// The resident columns may be empty for a unit-only row.
public class ImportService(CondoCareContext db, EmailService email)
{
    public static readonly string[] Columns = ["Block", "Floor", "UnitNo", "ResidentName", "Email", "Phone", "ResidentType"];

    public static string Template() =>
        string.Join(",", Columns) + "\r\n" +
        "C,3,C-03-01,Wong Kar Mun,wong.km@example.com,012-1112233,Owner\r\n" +
        "C,3,C-03-01,Lee Hui Min,lee.hm@example.com,,Tenant\r\n" +
        "C,3,C-03-02,,,,\r\n";

    // Splits one line into fields. Handles quoted fields with embedded delimiters and doubled quotes.
    public static List<string> ParseLine(string line, char delimiter)
    {
        var fields = new List<string>();
        var current = new StringBuilder();
        bool quoted = false;
        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];
            if (quoted)
            {
                if (c == '"' && i + 1 < line.Length && line[i + 1] == '"') { current.Append('"'); i++; }
                else if (c == '"') quoted = false;
                else current.Append(c);
            }
            else if (c == '"' && current.Length == 0) quoted = true;
            else if (c == delimiter) { fields.Add(current.ToString().Trim()); current.Clear(); }
            else current.Append(c);
        }
        fields.Add(current.ToString().Trim());
        return fields;
    }

    public static char DetectDelimiter(string header) =>
        header.Contains('\t') ? '\t' : header.Contains('|') ? '|' : header.Contains(';') && !header.Contains(',') ? ';' : ',';

    public async Task<ImportResultVM> ImportAsync(Stream stream, string fileName, Func<string, string> resetLink)
    {
        var result = new ImportResultVM { FileName = fileName };
        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        var lines = new List<string>();
        while (await reader.ReadLineAsync() is string l) lines.Add(l);

        if (lines.Count == 0)
        {
            result.Rows.Add(new ImportRowResult { Line = 0, Errors = ["The file is empty."] });
            return result;
        }

        char delimiter = DetectDelimiter(lines[0]);
        var header = ParseLine(lines[0], delimiter);
        if (!Columns.Take(3).All(c => header.Any(h => h.Equals(c, StringComparison.OrdinalIgnoreCase))))
        {
            result.Rows.Add(new ImportRowResult { Line = 1, Raw = lines[0], Errors = [$"The header must contain the columns: {string.Join(", ", Columns)}."] });
            return result;
        }
        int Col(string name) => header.FindIndex(h => h.Equals(name, StringComparison.OrdinalIgnoreCase));
        var index = Columns.ToDictionary(c => c, Col);

        // Existing data for duplicate checks.
        var units = await db.Units.ToListAsync();
        var existingEmails = (await db.Users.Select(u => u.Email).ToListAsync()).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var ownersByUnit = (await db.Users.Where(u => u.ResidentType == "Owner" && u.UnitId != null).Select(u => u.UnitId!.Value).ToListAsync()).ToHashSet();
        var fileEmails = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var newOwnerUnits = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var newUsers = new List<User>();

        for (int i = 1; i < lines.Count; i++)
        {
            if (string.IsNullOrWhiteSpace(lines[i])) continue;
            var row = new ImportRowResult { Line = i + 1, Raw = lines[i] };
            result.Rows.Add(row);

            var f = ParseLine(lines[i], delimiter);
            string Get(string c) => index[c] >= 0 && index[c] < f.Count ? f[index[c]] : "";

            // Unit part, validated with the UnitVM rules.
            var unitVm = new UnitVM { Block = Get("Block").ToUpperInvariant(), UnitNo = Get("UnitNo").ToUpperInvariant() };
            if (int.TryParse(Get("Floor"), out int floor)) unitVm.Floor = floor;
            else row.Errors.Add("Floor must be a whole number.");
            Validate(unitVm, row.Errors);

            // Resident part (optional), validated with the UserVM rules.
            string name = Get("ResidentName"), mail = Get("Email"), phone = Get("Phone"), type = Get("ResidentType");
            bool hasResident = name != "" || mail != "";
            UserVM? userVm = null;
            if (hasResident)
            {
                type = type == "" ? "Tenant" : char.ToUpper(type[0]) + type[1..].ToLower();
                userVm = new UserVM { Name = name, Email = mail, Phone = phone == "" ? null : phone, Role = Roles.Resident, ResidentType = type, UnitId = 0, Status = "Active" };
                Validate(userVm, row.Errors);
                if (mail != "" && existingEmails.Contains(mail)) row.Errors.Add($"Email {mail} is already registered.");
                if (mail != "" && !fileEmails.Add(mail)) row.Errors.Add($"Email {mail} appears more than once in the file.");
            }
            if (!row.Ok) continue;

            var unit = units.FirstOrDefault(u => u.Block.Equals(unitVm.Block, StringComparison.OrdinalIgnoreCase) && u.UnitNo.Equals(unitVm.UnitNo, StringComparison.OrdinalIgnoreCase));
            if (unit != null && unit.Floor != unitVm.Floor)
            {
                row.Errors.Add($"Unit {unit.UnitNo} already exists on floor {unit.Floor}.");
                continue;
            }
            if (userVm?.ResidentType == "Owner")
            {
                bool hasOwner = unit != null && ownersByUnit.Contains(unit.UnitId);
                if (hasOwner || !newOwnerUnits.Add(unitVm.Block + "|" + unitVm.UnitNo))
                {
                    row.Errors.Add($"Unit {unitVm.UnitNo} already has an owner (BR-15).");
                    continue;
                }
            }

            if (unit == null)
            {
                unit = new Unit { Block = unitVm.Block, Floor = unitVm.Floor!.Value, UnitNo = unitVm.UnitNo, RegistrationCode = UniqueCode(unitVm, units) };
                db.Units.Add(unit);
                units.Add(unit);
                result.UnitsCreated++;
                row.Summary = $"Unit {unit.UnitNo} created";
            }
            else row.Summary = $"Unit {unit.UnitNo} exists";

            if (userVm != null)
            {
                var user = new User
                {
                    Name = userVm.Name, Email = userVm.Email, Phone = userVm.Phone, Role = Roles.Resident,
                    ResidentType = userVm.ResidentType, Unit = unit, Status = "Active",
                    // Random password; the resident sets their own through the emailed link.
                    PasswordHash = SecurityHelper.HashPassword(SecurityHelper.NewToken())
                };
                db.Users.Add(user);
                newUsers.Add(user);
                existingEmails.Add(user.Email);
                result.ResidentsCreated++;
                row.Summary += $", {userVm.ResidentType!.ToLower()} {userVm.Name} added";
            }
        }

        await db.SaveChangesAsync();

        // Each imported resident gets a link to set their password (valid 24 hours, single use).
        foreach (var user in newUsers)
        {
            var token = new TokenRecord { UserId = user.UserId, Token = SecurityHelper.NewToken(), Purpose = "ResetPassword", Expiry = DateTime.Now.AddHours(24) };
            db.TokenRecords.Add(token);
            await db.SaveChangesAsync();
            await email.SendAsync(user.Email, user.Name, "Your CondoCare account is ready",
                $"<p>Dear {System.Net.WebUtility.HtmlEncode(user.Name)},</p><p>The management office has created your CondoCare account for unit {user.Unit!.UnitNo}. Please set your password to start using it. The link expires in 24 hours.</p>" +
                EmailService.Button(resetLink(token.Token), "Set my password"));
        }
        return result;
    }

    private static void Validate(object model, List<string> errors)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(model, new ValidationContext(model), results, validateAllProperties: true);
        errors.AddRange(results.Select(r => r.ErrorMessage ?? "Invalid value."));
    }

    private static string UniqueCode(UnitVM vm, List<Unit> units)
    {
        string code;
        do code = SecurityHelper.NewRegistrationCode(vm.Block, vm.Floor!.Value, vm.UnitNo);
        while (units.Any(u => u.RegistrationCode == code));
        return code;
    }

    public static string ErrorReport(ImportResultVM result)
    {
        var sb = new StringBuilder("Line,Error,Original row\r\n");
        foreach (var row in result.Rows.Where(r => !r.Ok))
            foreach (var e in row.Errors)
                sb.Append($"{row.Line},\"{e.Replace("\"", "\"\"")}\",\"{row.Raw.Replace("\"", "\"\"")}\"\r\n");
        return sb.ToString();
    }
}
