using CondoCare.Services;

namespace CondoCare.Models;

// Demo data for every role and module (AR-11). Runs only on an empty database:
//   dotnet run -- --seed
// Dates are relative to the day the seed runs, so the demo always has upcoming and past records.
public static class SeedData
{
    public const string DefaultPassword = "Password123";

    public static void Seed(CondoCareContext db, IWebHostEnvironment env)
    {
        if (db.Users.Any()) return;

        var now = DateTime.Now;
        var today = DateOnly.FromDateTime(now);
        DateTime At(int daysFromToday, int hour, int minute = 0) => today.AddDays(daysFromToday).ToDateTime(new TimeOnly(hour, minute));

        // Sample photos (free Pexels stock photos, see SeedPhotos/credits.csv) are kept in SeedPhotos/,
        // because wwwroot/uploads is not in git. Each seed copies them into wwwroot/uploads/{folder},
        // where uploaded photos live. Returns null if a photo is missing, so the record has no photo.
        string? Photo(string folder, string file)
        {
            string source = Path.Combine(env.ContentRootPath, "SeedPhotos", folder, file);
            if (!File.Exists(source)) return null;
            string dir = Path.Combine(env.WebRootPath, "uploads", folder);
            Directory.CreateDirectory(dir);
            File.Copy(source, Path.Combine(dir, file), overwrite: true);
            return file;
        }

        // ---------- Units (codes A-01-01 to B-02-04 are listed in the README) ----------
        Unit NewUnit(string block, int floor, string no, string code) => new() { Block = block, Floor = floor, UnitNo = no, RegistrationCode = code };
        var a0101 = NewUnit("A", 1, "A-01-01", "A0101-K7Q2");
        var a0102 = NewUnit("A", 1, "A-01-02", "A0102-M3X8");
        var b0203 = NewUnit("B", 2, "B-02-03", "B0203-P9D4");
        var b0204 = NewUnit("B", 2, "B-02-04", "B0204-T5H6");
        var a0201 = NewUnit("A", 2, "A-02-01", "A0201-W4N7");
        var a0202 = NewUnit("A", 2, "A-02-02", "A0202-R8C3");
        var b0301 = NewUnit("B", 3, "B-03-01", "B0301-H2Y6");
        var c0101 = NewUnit("C", 1, "C-01-01", "C0101-J5V9");
        var c0102 = NewUnit("C", 1, "C-01-02", "C0102-L7G2");
        var units = new[] { a0101, a0102, b0203, b0204, a0201, a0202, b0301, c0101, c0102 };
        db.Units.AddRange(units);

        // ---------- Users ----------
        string hash = SecurityHelper.HashPassword(DefaultPassword);
        User NewUser(string name, string email, string role, Unit? unit = null, string? type = null, string? phone = null, string status = "Active") => new()
        {
            Name = name, Email = email, Phone = phone, Role = role, Unit = unit, ResidentType = type, PasswordHash = hash, Status = status
        };

        var admin = NewUser("Management Office", "admin@condocare.test", Roles.Admin, phone: "03-12345678");
        var ownerA = NewUser("Tan Mei Ling", "owner.a@condocare.test", Roles.Resident, a0101, "Owner", "012-3456789");
        var tenantA = NewUser("Lim Wei Jie", "tenant.a@condocare.test", Roles.Resident, a0101, "Tenant", "013-4567890");
        var ownerB = NewUser("Siti Aminah", "owner.b@condocare.test", Roles.Resident, b0203, "Owner", "014-5678901");
        var tech = NewUser("Raj Kumar", "tech@condocare.test", Roles.Technician, phone: "016-7890123");
        var guard = NewUser("Ahmad Faiz", "guard@condocare.test", Roles.Guard, phone: "017-8901234");

        var ownerA2 = NewUser("Kumar Selvam", "kumar@condocare.test", Roles.Resident, a0102, "Owner", "012-2223344");
        var ownerB4 = NewUser("Chong Li Ying", "chong@condocare.test", Roles.Resident, b0204, "Owner", "019-3334455");
        var tenantB4 = NewUser("Farah Nadia", "farah@condocare.test", Roles.Resident, b0204, "Tenant", "011-23456789");
        var ownerA21 = NewUser("David Ong", "david@condocare.test", Roles.Resident, a0201, "Owner", "012-9988776");
        var ownerC1 = NewUser("Nurul Izzah", "nurul@condocare.test", Roles.Resident, c0101, "Owner", "013-8877665");
        var tech2 = NewUser("Lee Chun Hao", "tech2@condocare.test", Roles.Technician, phone: "016-5554433");
        var pendingVerified = NewUser("Wong Kar Wai", "wong@condocare.test", Roles.Resident, a0202, status: "Pending", phone: "012-6655443");
        var pendingNew = NewUser("Aisyah Rahman", "aisyah@condocare.test", Roles.Resident, b0301, status: "Pending");
        var inactive = NewUser("Former Tenant", "former@condocare.test", Roles.Resident, c0102, "Tenant", status: "Inactive");
        db.Users.AddRange(admin, ownerA, tenantA, ownerB, tech, guard, ownerA2, ownerB4, tenantB4, ownerA21, ownerC1, tech2, pendingVerified, pendingNew, inactive);

        // Email verified (used token) and not yet verified (open token).
        db.TokenRecords.AddRange(
            new TokenRecord { User = pendingVerified, Token = SecurityHelper.NewToken(), Purpose = "Activation", Expiry = now.AddHours(20), IsUsed = true },
            new TokenRecord { User = pendingNew, Token = SecurityHelper.NewToken(), Purpose = "Activation", Expiry = now.AddHours(23), IsUsed = false });

        // ---------- Announcements ----------
        db.Announcements.AddRange(
            new Announcement { Author = admin, Category = "Maintenance", Title = "Swimming pool maintenance", PublishAt = now.AddDays(-1),
                Content = "The swimming pool will be closed for cleaning this Saturday from 8 am to 12 pm. We apologise for the inconvenience." },
            new Announcement { Author = admin, Category = "Event", Title = "Community gotong-royong and potluck", PublishAt = now.AddDays(-4),
                Content = "Join your neighbours for a clean-up of the garden area followed by a potluck lunch at the BBQ pit.\nDate: last Sunday of the month, 8 am.\nGloves and bags will be provided." },
            new Announcement { Author = admin, Category = "Emergency", Title = "Water supply interruption", PublishAt = now.AddHours(-6),
                Content = "Due to a burst pipe on the main line, water supply to Block B will be interrupted from 2 pm to 6 pm today. Please store water in advance." },
            new Announcement { Author = admin, Category = "General", Title = "New visitor registration through CondoCare", PublishAt = now.AddDays(-10),
                Content = "From this month, please pre-register your visitors in CondoCare. Visitors show their QR pass at the guard house for faster entry." },
            new Announcement { Author = admin, Category = "General", Title = "Maintenance fee reminder", PublishAt = now.AddDays(-20),
                Content = "Monthly maintenance fees are due within 14 days of the invoice date. You can now pay online with a card." },
            new Announcement { Author = admin, Category = "Event", Title = "Year-end party (scheduled)", PublishAt = now.AddDays(3),
                Content = "This announcement is scheduled and will be visible to residents in 3 days." });

        // ---------- Messages ----------
        db.Messages.AddRange(
            new Message { Sender = tenantA, Receiver = admin, Body = "Hi, may I know when the gym will reopen?", SentAt = now.AddDays(-2).AddHours(-3) },
            new Message { Sender = admin, Receiver = tenantA, Body = "Hi Wei Jie, the gym reopens this Friday after the equipment check.", SentAt = now.AddDays(-2).AddHours(-2) },
            new Message { Sender = tenantA, Receiver = admin, Body = "Great, thank you!", SentAt = now.AddDays(-2).AddHours(-2).AddMinutes(5) },
            new Message { Sender = ownerB, Receiver = ownerA, Body = "Hi Mei Ling, are you still interested in the study table?", SentAt = now.AddHours(-5) },
            new Message { Sender = ownerA, Receiver = ownerB, Body = "Yes! Can I collect it this evening around 8 pm?", SentAt = now.AddHours(-4) },
            new Message { Sender = ownerB4, Receiver = admin, Body = "The corridor light outside B-02-04 has been flickering for a week.", SentAt = now.AddDays(-1) });

        // ---------- Facilities ----------
        var badminton = new Facility { Name = "Badminton Court", Category = "Sports", Description = "Indoor badminton court with two nets and LED lighting. Bring your own rackets and shuttlecocks.",
            OpenTime = new TimeOnly(8, 0), CloseTime = new TimeOnly(22, 0), Fee = 0m, RequiresApproval = false, MaxBookingsPerDay = 2, IsActive = true };
        var bbq = new Facility { Name = "BBQ Pit", Category = "Function Rooms and BBQ", Description = "Covered BBQ pit beside the pool for up to 20 people. Grill, tables and a sink are provided. Please clean up after use.",
            OpenTime = new TimeOnly(10, 0), CloseTime = new TimeOnly(22, 0), Fee = 50m, RequiresApproval = false, MaxBookingsPerDay = 1, IsActive = true };
        var hall = new Facility { Name = "Function Hall", Category = "Function Rooms and BBQ", Description = "Air-conditioned hall for up to 80 guests, with tables, chairs and a sound system. Suitable for birthdays and gatherings.",
            OpenTime = new TimeOnly(8, 0), CloseTime = new TimeOnly(20, 0), Fee = 200m, RequiresApproval = true, MaxBookingsPerDay = 1, IsActive = true };
        var tennis = new Facility { Name = "Tennis Court", Category = "Sports", Description = "Outdoor hard court with floodlights for evening play.",
            OpenTime = new TimeOnly(7, 0), CloseTime = new TimeOnly(22, 0), Fee = 10m, RequiresApproval = false, MaxBookingsPerDay = 2, IsActive = true };
        var gym = new Facility { Name = "Gym Room", Category = "Fitness", Description = "Treadmills, a rowing machine and free weights. Maximum one hour per booking slot.",
            OpenTime = new TimeOnly(6, 0), CloseTime = new TimeOnly(23, 0), Fee = 0m, RequiresApproval = false, MaxBookingsPerDay = 1, IsActive = true };
        var karaoke = new Facility { Name = "Karaoke Room", Category = "Recreation", Description = "Closed for renovation.",
            OpenTime = new TimeOnly(10, 0), CloseTime = new TimeOnly(22, 0), Fee = 30m, RequiresApproval = false, MaxBookingsPerDay = 1, IsActive = false };
        badminton.PhotoFileName = Photo("facilities", "badminton.jpg");
        bbq.PhotoFileName = Photo("facilities", "bbq.jpg");
        hall.PhotoFileName = Photo("facilities", "hall.jpg");
        tennis.PhotoFileName = Photo("facilities", "tennis.jpg");
        gym.PhotoFileName = Photo("facilities", "gym.jpg");
        karaoke.PhotoFileName = Photo("facilities", "karaoke.jpg");
        db.Facilities.AddRange(badminton, bbq, hall, tennis, gym, karaoke);
        db.BlockedSlots.AddRange(
            new BlockedSlot { Facility = badminton, Date = today.AddDays(5), StartTime = new TimeOnly(8, 0), EndTime = new TimeOnly(12, 0), Reason = "Floor polishing" },
            new BlockedSlot { Facility = tennis, Date = today.AddDays(2), StartTime = new TimeOnly(14, 0), EndTime = new TimeOnly(18, 0), Reason = "Net replacement" });

        // ---------- Billing helpers (invoice and receipt numbers per month) ----------
        var invoiceSeq = new Dictionary<string, int>();
        var receiptSeq = new Dictionary<string, int>();
        int onlineSeq = 0;   // online payments without a given method take turns: Credit, Debit, TNG
        string Next(Dictionary<string, int> seq, string prefix, DateTime when)
        {
            string key = when.ToString("yyyyMM");
            seq[key] = seq.GetValueOrDefault(key) + 1;
            return $"{prefix}-{key}-{seq[key]:D4}";
        }
        Invoice NewInvoice(string type, Unit unit, User? payer, decimal amount, DateTime issued, DateOnly due, string status,
            Booking? booking = null, ParkingRental? rental = null, ServiceRequest? request = null, DateTime? paidAt = null, string? method = null)
        {
            var inv = new Invoice { InvoiceNo = Next(invoiceSeq, "INV", issued), Type = type, Unit = unit, Payer = payer, Amount = amount, IssuedAt = issued,
                DueDate = due, Status = status, Booking = booking, ParkingRental = rental, ServiceRequest = request };
            db.Invoices.Add(inv);
            if (paidAt is DateTime p)
                db.Payments.Add(new Payment { Invoice = inv, Amount = amount, Method = method ?? PaymentMethod.Online[onlineSeq++ % PaymentMethod.Online.Length], PaidAt = p, ReceiptNo = Next(receiptSeq, "RCP", p) });
            return inv;
        }

        // Monthly maintenance fees for the last three months.
        var owners = new Dictionary<Unit, User?> { [a0101] = ownerA, [a0102] = ownerA2, [b0203] = ownerB, [b0204] = ownerB4, [a0201] = ownerA21, [a0202] = null, [b0301] = null, [c0101] = ownerC1, [c0102] = null };
        var thisMonth = new DateTime(now.Year, now.Month, 1);
        for (int back = 2; back >= 0; back--)
        {
            var issued = thisMonth.AddMonths(-back).AddHours(9);
            var due = DateOnly.FromDateTime(issued.AddDays(14));
            int i = 0;
            foreach (var (unit, owner) in owners)
            {
                i++;
                decimal fee = unit.Block == "C" ? 300m : 250m;
                if (back == 2)
                    NewInvoice("Maintenance", unit, owner, fee, issued, due, i == 7 ? InvoiceStatus.Overdue : InvoiceStatus.Paid, paidAt: i == 7 ? null : issued.AddDays(3 + i), method: i % 3 == 0 ? PaymentMethod.Offline : null);
                else if (back == 1)
                    NewInvoice("Maintenance", unit, owner, fee, issued, due, i is 4 or 7 or 8 ? InvoiceStatus.Overdue : InvoiceStatus.Paid, paidAt: i is 4 or 7 or 8 ? null : issued.AddDays(2 + i), method: i % 4 == 0 ? PaymentMethod.Offline : null);
                else
                {
                    bool paid = i is 3 or 5 && issued.AddDays(2) < now;
                    NewInvoice("Maintenance", unit, owner, fee, issued, due, paid ? InvoiceStatus.Paid : (due < today ? InvoiceStatus.Overdue : InvoiceStatus.Unpaid), paidAt: paid ? issued.AddDays(2) : null);
                }
            }
        }

        // ---------- Bookings ----------
        Booking NewBooking(Facility f, User u, int day, int start, int end, string status, string? reason = null)
        {
            var b = new Booking { Facility = f, User = u, Date = today.AddDays(day), StartTime = new TimeOnly(start, 0), EndTime = new TimeOnly(end, 0), Status = status, RejectReason = reason };
            db.Bookings.Add(b);
            return b;
        }

        // Upcoming.
        var bbqPending = NewBooking(bbq, ownerA, 3, 16, 18, BookingStatus.PendingPayment);
        NewInvoice("Booking", a0101, ownerA, bbq.Fee, now.AddHours(-2), today.AddDays(3), InvoiceStatus.Unpaid, booking: bbqPending);
        var hallPending = NewBooking(hall, ownerB, 9, 10, 12, BookingStatus.PendingApproval);
        NewBooking(hall, ownerA21, 12, 14, 16, BookingStatus.PendingApproval);
        NewBooking(badminton, tenantA, 1, 20, 22, BookingStatus.Confirmed);
        NewBooking(badminton, ownerB4, 2, 18, 20, BookingStatus.Confirmed);
        var tennisPaid = NewBooking(tennis, ownerA2, 4, 19, 21, BookingStatus.Confirmed);
        NewInvoice("Booking", a0102, ownerA2, tennis.Fee, now.AddDays(-1), today.AddDays(2), InvoiceStatus.Paid, booking: tennisPaid, paidAt: now.AddDays(-1).AddMinutes(10));
        NewBooking(gym, tenantB4, 1, 7, 8, BookingStatus.Confirmed);
        var bbqConfirmed = NewBooking(bbq, ownerC1, 6, 18, 20, BookingStatus.Confirmed);
        NewInvoice("Booking", c0101, ownerC1, bbq.Fee, now.AddDays(-2), today.AddDays(1), InvoiceStatus.Paid, booking: bbqConfirmed, paidAt: now.AddDays(-2).AddHours(1));

        // Today.
        NewBooking(badminton, ownerA, 0, 20, 21, BookingStatus.Confirmed);
        NewBooking(gym, ownerA21, 0, 18, 19, BookingStatus.Confirmed);
        NewBooking(badminton, tenantB4, 0, 8, 9, BookingStatus.Confirmed);

        // Past, for the history and reports.
        var rnd = new Random(7);
        var residents = new[] { ownerA, tenantA, ownerB, ownerA2, ownerB4, tenantB4, ownerA21, ownerC1 };
        var unitOf = new Dictionary<User, Unit> { [ownerA] = a0101, [tenantA] = a0101, [ownerB] = b0203, [ownerA2] = a0102, [ownerB4] = b0204, [tenantB4] = b0204, [ownerA21] = a0201, [ownerC1] = c0101 };
        var pastFacilities = new[] { badminton, badminton, tennis, gym, bbq, badminton, tennis, hall };
        for (int d = 1; d <= 55; d += 2)
        {
            var f = pastFacilities[d % pastFacilities.Length];
            var u = residents[rnd.Next(residents.Length)];
            int start = Math.Max(f.OpenTime.Hour, 9 + rnd.Next(0, 9));
            int length = f == gym ? 1 : 2;
            if (start + length > f.CloseTime.Hour) start = f.CloseTime.Hour - length;
            int roll = rnd.Next(10);
            string status = roll < 7 ? BookingStatus.Completed : roll == 7 ? BookingStatus.Cancelled : roll == 8 ? BookingStatus.NoShow : (f.RequiresApproval ? BookingStatus.Rejected : BookingStatus.Completed);
            var b = NewBooking(f, u, -d, start, start + length, status, status == BookingStatus.Rejected ? "The hall is reserved for the AGM on this day." : null);
            if (f.Fee > 0 && status != BookingStatus.Rejected)
            {
                var issued = b.Date.ToDateTime(new TimeOnly(9, 0)).AddDays(-3);
                string invStatus = status == BookingStatus.Cancelled ? InvoiceStatus.Refunded : InvoiceStatus.Paid;
                NewInvoice("Booking", unitOf[u], u, f.Fee, issued, b.Date, invStatus, booking: b, paidAt: issued.AddHours(2));
            }
        }

        // ---------- Community board ----------
        var table = new CommunityPost { Type = "Sell", Title = "Used study table", Description = "Solid wood study table, 120 x 60 cm. Good condition, self pick-up at Block B.", Price = 80m, Status = "Open", CreatedAt = now.AddDays(-2), User = ownerB };
        var stroller = new CommunityPost { Type = "Giveaway", Title = "Baby stroller", Description = "Our kids have outgrown it. Free to a good home. Some scratches but works well.", Status = "Open", CreatedAt = now.AddDays(-1), User = ownerA21 };
        var drill = new CommunityPost { Type = "Request", Title = "Borrow a power drill", Description = "Looking to borrow a power drill this weekend to put up shelves. Happy to return it with a box of kuih!", Status = "Open", CreatedAt = now.AddHours(-8), User = tenantB4 };
        var bike = new CommunityPost { Type = "Sell", Title = "Kids bicycle 16 inch", Description = "Blue kids bicycle with training wheels. Suitable for ages 4 to 7.", Price = 120m, Status = "Closed", CreatedAt = now.AddDays(-12), User = ownerA };
        var spam = new CommunityPost { Type = "Sell", Title = "Cheap loans, call now!!!", Description = "Fast approval, no documents needed.", Price = 1m, Status = "Hidden", CreatedAt = now.AddDays(-3), User = tenantA };
        var plants = new CommunityPost { Type = "Giveaway", Title = "Pothos plant cuttings", Description = "Rooted pothos cuttings in small pots. Collect from A-01-02.", Status = "Open", CreatedAt = now.AddDays(-5), User = ownerA2 };
        table.PhotoFileName = Photo("posts", "study-table.jpg");
        stroller.PhotoFileName = Photo("posts", "stroller.jpg");
        drill.PhotoFileName = Photo("posts", "drill.jpg");
        bike.PhotoFileName = Photo("posts", "bicycle.jpg");
        plants.PhotoFileName = Photo("posts", "pothos.jpg");
        db.CommunityPosts.AddRange(table, stroller, drill, bike, spam, plants);
        db.CommunityComments.AddRange(
            new CommunityComment { CommunityPost = table, User = tenantA, Text = "Is it still available?", CreatedAt = now.AddDays(-2).AddHours(2) },
            new CommunityComment { CommunityPost = table, User = ownerB, Text = "Yes it is, feel free to drop by.", CreatedAt = now.AddDays(-2).AddHours(3) },
            new CommunityComment { CommunityPost = stroller, User = ownerB4, Text = "We would love it for our niece. I will message you.", CreatedAt = now.AddHours(-20) },
            new CommunityComment { CommunityPost = drill, User = ownerA2, Text = "I have one, you can borrow it on Saturday.", CreatedAt = now.AddHours(-6) },
            new CommunityComment { CommunityPost = bike, User = ownerC1, Text = "Sold to me, thanks!", CreatedAt = now.AddDays(-10) });

        // ---------- Complaints ----------
        Complaint NewComplaint(User r, string cat, string title, string desc, string status, int daysAgo, User? pic = null, string? remarks = null, int? rating = null, string? feedback = null, string? photo = null)
        {
            var c = new Complaint { Resident = r, Category = cat, Title = title, Description = desc, Status = status, CreatedAt = now.AddDays(-daysAgo).AddHours(-rnd.Next(1, 8)),
                AssignedTo = pic, Remarks = remarks, Rating = rating, Feedback = feedback, PhotoFileName = photo == null ? null : Photo("complaints", photo) };
            db.Complaints.Add(c);
            return c;
        }
        NewComplaint(tenantA, "Plumbing", "Leaking pipe in kitchen", "Water is leaking under the kitchen sink since yesterday. The cabinet floor is wet.", ComplaintStatus.Assigned, 1, tech, "I will check it tomorrow morning.", photo: "leaking-pipe.jpg");
        NewComplaint(ownerB4, "Electrical", "Flickering corridor light", "The corridor light outside B-02-04 has been flickering for a week, it is dark at night.", ComplaintStatus.New, 0, photo: "corridor-light.jpg");
        NewComplaint(ownerA2, "Lift", "Lift B stuck at level 3", "Lift B stopped between floors for about 5 minutes this morning. Please check urgently.", ComplaintStatus.InProgress, 2, tech2, "Lift contractor called. Parts arriving tomorrow.", photo: "lift.jpg");
        NewComplaint(ownerA, "Cleanliness", "Rubbish not collected", "The rubbish room on level 1 Block A was not cleared over the weekend and smells bad.", ComplaintStatus.Resolved, 4, tech, "Rubbish cleared and the room was washed. Cleaner schedule updated.", photo: "rubbish.jpg");
        NewComplaint(ownerC1, "Pest Control", "Cockroaches near the lobby", "Many cockroaches near the Block C lobby mailbox area in the evening.", ComplaintStatus.Closed, 15, tech2, "Pest control treatment done on all ground-floor areas.", 5, "Very fast response, thank you!", photo: "cockroach.jpg");
        NewComplaint(ownerB, "Noise", "Renovation noise after 6 pm", "Unit above is drilling after 6 pm on weekdays.", ComplaintStatus.Closed, 20, tech, "Reminder sent to the unit owner about renovation hours.", 4, "Better now.");
        NewComplaint(tenantB4, "Common Area", "Broken bench at the playground", "One of the wooden benches at the playground has a broken plank, kids may get hurt.", ComplaintStatus.Closed, 30, tech2, "Plank replaced.", 3, "Took a while but fixed.", photo: "broken-bench.jpg");
        NewComplaint(ownerA21, "Security", "Gate barrier not closing", "The car park barrier at the side entrance stays open.", ComplaintStatus.Rejected, 8, null, "This barrier is managed by the developer. We have forwarded the report to them.", photo: "barrier.jpg");
        NewComplaint(ownerA, "Plumbing", "Low water pressure", "Water pressure in the master bathroom is very low.", ComplaintStatus.Closed, 40, tech, "Valve cleaned.", 4, null);
        NewComplaint(tenantA, "Electrical", "Power socket sparking", "The power socket in the living room sparked when plugging in.", ComplaintStatus.Closed, 50, tech2, "Socket replaced.", 5, "Thank you for the quick fix.", photo: "socket.jpg");

        // ---------- Services ----------
        var aircon = new Service { Name = "Air-Conditioner Cleaning", Description = "Cleaning of one wall-mounted unit, including filter wash and gas check.", Fee = 120m, IsActive = true };
        var cleaning = new Service { Name = "House Cleaning", Description = "Three hours of general house cleaning by two cleaners.", Fee = 80m, IsActive = true };
        var plumbing = new Service { Name = "Plumbing Check", Description = "Inspection of taps, pipes and water heater.", Fee = 50m, IsActive = true };
        var bulb = new Service { Name = "Light Bulb Replacement", Description = "Replacement of up to five bulbs (bulbs not included).", Fee = 0m, IsActive = true };
        var curtain = new Service { Name = "Curtain Washing", Description = "No longer offered.", Fee = 60m, IsActive = false };
        db.Services.AddRange(aircon, cleaning, plumbing, bulb, curtain);

        db.ServiceRequests.Add(new ServiceRequest { Service = aircon, Resident = ownerB, PreferredDate = today.AddDays(4), PreferredTime = new TimeOnly(10, 0), Status = ServiceRequestStatus.Requested, Remarks = "Two units in the bedrooms." });
        db.ServiceRequests.Add(new ServiceRequest { Service = bulb, Resident = tenantB4, PreferredDate = today.AddDays(2), PreferredTime = new TimeOnly(15, 0), Status = ServiceRequestStatus.Requested });
        var srConfirmed = new ServiceRequest { Service = cleaning, Resident = ownerA2, Technician = tech2, PreferredDate = today.AddDays(1), PreferredTime = new TimeOnly(9, 0), Status = ServiceRequestStatus.Confirmed };
        db.ServiceRequests.Add(srConfirmed);
        NewInvoice("Service", a0102, ownerA2, cleaning.Fee, now.AddDays(-1), today.AddDays(6), InvoiceStatus.Unpaid, request: srConfirmed);
        var srProgress = new ServiceRequest { Service = plumbing, Resident = ownerA, Technician = tech, PreferredDate = today, PreferredTime = new TimeOnly(11, 0), Status = ServiceRequestStatus.InProgress, Remarks = "Water heater makes a noise." };
        db.ServiceRequests.Add(srProgress);
        NewInvoice("Service", a0101, ownerA, plumbing.Fee, now.AddDays(-3), today.AddDays(4), InvoiceStatus.Paid, request: srProgress, paidAt: now.AddDays(-3).AddHours(4));
        var srDone = new ServiceRequest { Service = aircon, Resident = ownerC1, Technician = tech, PreferredDate = today.AddDays(-12), PreferredTime = new TimeOnly(14, 0), Status = ServiceRequestStatus.Completed, Remarks = "Three units cleaned." };
        db.ServiceRequests.Add(srDone);
        NewInvoice("Service", c0101, ownerC1, aircon.Fee, now.AddDays(-15), today.AddDays(-8), InvoiceStatus.Paid, request: srDone, paidAt: now.AddDays(-13));
        db.ServiceRequests.Add(new ServiceRequest { Service = cleaning, Resident = tenantA, PreferredDate = today.AddDays(-5), PreferredTime = new TimeOnly(10, 0), Status = ServiceRequestStatus.Cancelled });

        // ---------- Parking ----------
        ParkingLot Lot(string zone, string no, string type, Unit? unit = null, string? status = null, decimal? rent = null) => new()
        {
            Zone = zone, LotNo = no, Type = type, Unit = unit, Status = status ?? (unit != null ? "Assigned" : "Available"), IsForRent = rent != null, MonthlyPrice = rent
        };
        var p1001 = Lot("P1", "001", "Resident", a0101);
        var p1002 = Lot("P1", "002", "Resident", b0203, rent: 150m);
        var p1004 = Lot("P1", "004", "Resident", a0102, rent: 120m);
        var p1006 = Lot("P1", "006", "Resident", a0201, rent: 130m);
        var lots = new List<ParkingLot>
        {
            p1001, p1002, Lot("P1", "003", "Resident"), p1004, Lot("P1", "005", "Resident", b0204), p1006,
            Lot("P1", "007", "Resident", c0101), Lot("P1", "008", "Resident", status: "UnderMaintenance"), Lot("P1", "009", "Resident"), Lot("P1", "010", "Resident", a0101),
            Lot("P2", "001", "Resident", c0101), Lot("P2", "002", "Resident"), Lot("P2", "003", "Resident", b0203), Lot("P2", "004", "Resident"),
            Lot("P2", "005", "Resident", a0202), Lot("P2", "006", "Resident"),
            Lot("V", "001", "Visitor"), Lot("V", "002", "Visitor"), Lot("V", "003", "Visitor"), Lot("V", "004", "Visitor", status: "UnderMaintenance")
        };
        db.ParkingLots.AddRange(lots);

        // Active rental of P1-002 (owner B) by owner A2, paid.
        var activeRental = new ParkingRental { ParkingLot = p1002, Renter = ownerA2, StartDate = today.AddDays(-20), EndDate = today.AddDays(10), Status = RentalStatus.Active };
        db.ParkingRentals.Add(activeRental);
        NewInvoice("Parking", a0102, ownerA2, 150m, now.AddDays(-24), today.AddDays(-20), InvoiceStatus.Paid, rental: activeRental, paidAt: now.AddDays(-23));
        // Pending request for P1-002 after the active rental ends.
        db.ParkingRentals.Add(new ParkingRental { ParkingLot = p1002, Renter = tenantA, StartDate = today.AddDays(12), EndDate = today.AddDays(41), Status = RentalStatus.Pending });
        // Pending request for owner A2's lot by owner B4.
        db.ParkingRentals.Add(new ParkingRental { ParkingLot = p1004, Renter = ownerB4, StartDate = today.AddDays(3), EndDate = today.AddDays(32), Status = RentalStatus.Pending });
        // Ended rental with income in an earlier month.
        var ended = new ParkingRental { ParkingLot = p1006, Renter = ownerC1, StartDate = today.AddDays(-65), EndDate = today.AddDays(-36), Status = RentalStatus.Ended };
        db.ParkingRentals.Add(ended);
        NewInvoice("Parking", c0101, ownerC1, 130m, now.AddDays(-68), today.AddDays(-65), InvoiceStatus.Paid, rental: ended, paidAt: now.AddDays(-67));

        // ---------- Visitors ----------
        VisitorPass Pass(User host, string name, string phone, string? plate, int day, string status, DateTime? inAt = null, DateTime? outAt = null)
        {
            var v = new VisitorPass { User = host, VisitorName = name, VisitorPhone = phone, VehiclePlate = plate, VisitDate = today.AddDays(day), QrCode = SecurityHelper.NewToken(),
                Status = status, CheckInTime = inAt, CheckOutTime = outAt };
            db.VisitorPasses.Add(v);
            return v;
        }
        Pass(ownerB, "Nurul Huda", "012-4417823", "WXY1234", 1, VisitorStatus.Registered);
        Pass(ownerA, "Jason Tan", "016-2289034", "VAB2345", 0, VisitorStatus.Registered);
        Pass(tenantA, "Grab Food rider", "011-50123987", null, 0, VisitorStatus.Registered);
        Pass(ownerA2, "Priya Devi", "019-3345120", "BKL889", 0, VisitorStatus.CheckedIn, At(0, 9, 15));
        Pass(ownerC1, "Hafiz Azman", "013-7782410", "JQP4521", -1, VisitorStatus.CheckedOut, At(-1, 14, 5), At(-1, 17, 40));
        Pass(ownerB4, "Mr Lim (aircon)", "012-9906532", "PKN771", -3, VisitorStatus.CheckedOut, At(-3, 10, 0), At(-3, 12, 30));
        Pass(ownerA21, "Sarah Lee", "017-6623418", null, 2, VisitorStatus.Registered);
        Pass(tenantB4, "Cousin Amir", "014-8812076", "WTR9090", -2, VisitorStatus.Cancelled);
        Pass(ownerA, "Old friend", "018-2234901", null, -4, VisitorStatus.Expired);

        db.SaveChanges();
    }
}
