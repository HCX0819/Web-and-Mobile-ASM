using CondoCare.Models;
using CondoCare.Services;
using CondoCare.ViewModels.Parking;
using CondoCare.ViewModels.Shared;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace CondoCare.Controllers;

// Module 8: Parking lot maintenance and Module 9: Parking rental (PIC: Teo).
public class ParkingController(CondoCareContext db, InvoiceService invoices, NotificationService notify) : BaseController
{
    private static DateOnly Today => DateOnly.FromDateTime(DateTime.Now);

    // Rentals that hold the lot for their period (BR-17).
    private static readonly string[] HoldingStatuses = [RentalStatus.Approved, RentalStatus.Active];

    // Rental price: monthly price for each started 30-day month.
    public static int Months(DateOnly start, DateOnly end) => Math.Max(1, (int)Math.Ceiling((end.DayNumber - start.DayNumber + 1) / 30.0));

    // A rental can be at most 3 billing months (3 x 30 days, both dates counted).
    public const int MaxRentalMonths = 3;
    public const int MaxRentalDays = MaxRentalMonths * 30;

    // ================= Admin: lots (FR-8.1 to FR-8.3) =================

    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Index(string? zone, string? type, string? status, int? unitId, string? search, int page = 1)
    {
        var query = db.ParkingLots.Include(p => p.Unit).Include(p => p.Rentals).ThenInclude(r => r.Renter).AsQueryable();
        if (!string.IsNullOrEmpty(zone)) query = query.Where(p => p.Zone == zone);
        if (!string.IsNullOrEmpty(type)) query = query.Where(p => p.Type == type);
        if (!string.IsNullOrEmpty(status)) query = query.Where(p => p.Status == status);
        if (unitId != null) query = query.Where(p => p.UnitId == unitId);
        if (!string.IsNullOrWhiteSpace(search)) query = query.Where(p => p.LotNo.Contains(search));

        ViewBag.Zone = zone; ViewBag.Type = type; ViewBag.Status = status; ViewBag.Search = search;
        ViewBag.Zones = await db.ParkingLots.Select(p => p.Zone).Distinct().OrderBy(z => z).ToListAsync();
        ViewBag.Units = new SelectList(await db.Units.OrderBy(u => u.UnitNo).ToListAsync(), "UnitId", "UnitNo", unitId);
        return View(await PagedList<ParkingLot>.CreateAsync(query.OrderBy(p => p.Zone).ThenBy(p => p.LotNo), page, 20));
    }

    // AF-11: interactive map, refreshed by AJAX.
    [Authorize(Roles = Roles.Admin)]
    public IActionResult Map() => View();

    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> MapData()
    {
        var lots = await db.ParkingLots.Include(p => p.Unit)
            .Include(p => p.Rentals.Where(r => r.Status == RentalStatus.Active)).ThenInclude(r => r.Renter).ThenInclude(u => u.Unit)
            .OrderBy(p => p.Zone).ThenBy(p => p.LotNo).ToListAsync();
        return Json(lots.Select(p =>
        {
            var rental = p.Rentals.FirstOrDefault();
            return new
            {
                id = p.ParkingLotId, lotNo = p.LotNo, zone = p.Zone, type = p.Type, status = p.Status,
                display = p.Status == "Assigned" && rental != null ? "Rented" : p.Status,
                unit = p.Unit?.UnitNo, forRent = p.IsForRent, price = p.MonthlyPrice,
                renter = rental == null ? null : $"{rental.Renter.Name} ({rental.Renter.Unit?.UnitNo})",
                rentalEnd = rental?.EndDate.ToString("dd MMM yyyy")
            };
        }));
    }

    private async Task LoadUnitsAsync(int? selected) =>
        ViewBag.Units = new SelectList(await db.Units.OrderBy(u => u.Block).ThenBy(u => u.UnitNo).ToListAsync(), "UnitId", "UnitNo", selected);

    private async Task ValidateLotAsync(ParkingLotVM vm, ParkingLot? existing)
    {
        if (await db.ParkingLots.AnyAsync(p => p.Zone == vm.Zone && p.LotNo == vm.LotNo && p.ParkingLotId != vm.ParkingLotId))
            ModelState.AddModelError(nameof(vm.LotNo), $"Lot {vm.LotNo} already exists in zone {vm.Zone}.");
        if (vm.UnitId != null && vm.Type == "Visitor")
            ModelState.AddModelError(nameof(vm.UnitId), "Visitor lots cannot be assigned to a unit.");
        if (vm.UnitId != null && !await db.Units.AnyAsync(u => u.UnitId == vm.UnitId))
            ModelState.AddModelError(nameof(vm.UnitId), "Choose a valid unit.");
        if (vm.Status == "Assigned" && vm.UnitId == null)
            ModelState.AddModelError(nameof(vm.UnitId), "Choose the unit for an assigned lot.");

        // A lot with an active rental cannot be unassigned or moved to another unit.
        if (existing != null && existing.UnitId != null && existing.UnitId != vm.UnitId
            && await db.ParkingRentals.AnyAsync(r => r.ParkingLotId == existing.ParkingLotId && (r.Status == RentalStatus.Active || r.Status == RentalStatus.Approved || r.Status == RentalStatus.Pending)))
            ModelState.AddModelError(nameof(vm.UnitId), "This lot has an active or pending rental, so its unit cannot be changed.");
    }

    private static void Apply(ParkingLot lot, ParkingLotVM vm)
    {
        lot.LotNo = vm.LotNo; lot.Zone = vm.Zone; lot.Type = vm.Type;
        bool unitChanged = lot.UnitId != vm.UnitId;
        lot.UnitId = vm.UnitId;
        // Status follows the assignment unless the lot is under maintenance.
        lot.Status = vm.Status == "UnderMaintenance" ? "UnderMaintenance" : vm.UnitId != null ? "Assigned" : "Available";
        if (unitChanged || lot.UnitId == null || lot.Status == "UnderMaintenance") { lot.IsForRent = false; lot.MonthlyPrice = null; }
    }

    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Create()
    {
        await LoadUnitsAsync(null);
        return View("Edit", new ParkingLotVM());
    }

    [Authorize(Roles = Roles.Admin), HttpPost]
    public async Task<IActionResult> Create(ParkingLotVM vm)
    {
        vm.Zone = vm.Zone?.Trim().ToUpperInvariant() ?? ""; vm.LotNo = vm.LotNo?.Trim().ToUpperInvariant() ?? "";
        if (ModelState.IsValid) await ValidateLotAsync(vm, null);
        if (!ModelState.IsValid) { await LoadUnitsAsync(vm.UnitId); return View("Edit", vm); }

        var lot = new ParkingLot();
        Apply(lot, vm);
        db.ParkingLots.Add(lot);
        await db.SaveChangesAsync();
        Success($"Lot {lot.Zone}-{lot.LotNo} added.");
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Edit(int id)
    {
        var lot = await db.ParkingLots.FindAsync(id);
        if (lot == null) return NotFound();
        await LoadUnitsAsync(lot.UnitId);
        return View(new ParkingLotVM { ParkingLotId = lot.ParkingLotId, LotNo = lot.LotNo, Zone = lot.Zone, Type = lot.Type, Status = lot.Status, UnitId = lot.UnitId });
    }

    [Authorize(Roles = Roles.Admin), HttpPost]
    public async Task<IActionResult> Edit(int id, ParkingLotVM vm)
    {
        var lot = await db.ParkingLots.FindAsync(id);
        if (lot == null) return NotFound();
        vm.ParkingLotId = id;
        vm.Zone = vm.Zone?.Trim().ToUpperInvariant() ?? ""; vm.LotNo = vm.LotNo?.Trim().ToUpperInvariant() ?? "";
        if (ModelState.IsValid) await ValidateLotAsync(vm, lot);
        if (!ModelState.IsValid) { await LoadUnitsAsync(vm.UnitId); return View(vm); }

        Apply(lot, vm);
        await db.SaveChangesAsync();
        Success($"Lot {lot.Zone}-{lot.LotNo} updated.");
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = Roles.Admin), HttpPost]
    public async Task<IActionResult> Delete(int id)
    {
        var lot = await db.ParkingLots.FindAsync(id);
        if (lot == null) return NotFound();
        if (await db.ParkingRentals.AnyAsync(r => r.ParkingLotId == id))
        {
            Error($"Lot {lot.Zone}-{lot.LotNo} has rental history. Set it to Under Maintenance to take it out of use.");
            return RedirectToAction(nameof(Index));
        }
        db.ParkingLots.Remove(lot);
        await db.SaveChangesAsync();
        Success($"Lot {lot.Zone}-{lot.LotNo} removed.");
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Rentals(string? status, string? search, int page = 1)
    {
        var query = db.ParkingRentals.Include(r => r.ParkingLot).ThenInclude(p => p.Unit).Include(r => r.Renter).ThenInclude(u => u.Unit).AsQueryable();
        if (!string.IsNullOrEmpty(status)) query = query.Where(r => r.Status == status);
        if (!string.IsNullOrWhiteSpace(search)) query = query.Where(r => r.Renter.Name.Contains(search) || r.ParkingLot.LotNo.Contains(search));
        ViewBag.Status = status; ViewBag.Search = search;
        return View(await PagedList<ParkingRental>.CreateAsync(query.OrderByDescending(r => r.StartDate), page, 15));
    }

    // ================= Resident: my lots and offers (FR-8.4, FR-9.1) =================

    [Authorize(Roles = Roles.Resident)]
    public async Task<IActionResult> Mine()
    {
        int? unitId = CurrentUnitId;
        ViewBag.Lots = await db.ParkingLots.Where(p => p.UnitId == unitId)
            .Include(p => p.Rentals.Where(r => r.Status == RentalStatus.Active || r.Status == RentalStatus.Approved || r.Status == RentalStatus.Pending)).ThenInclude(r => r.Renter)
            .OrderBy(p => p.Zone).ThenBy(p => p.LotNo).ToListAsync();
        ViewBag.MyRentals = await db.ParkingRentals.Include(r => r.ParkingLot).Include(r => r.Invoices)
            .Where(r => r.RenterId == CurrentUserId && (r.Status == RentalStatus.Active || r.Status == RentalStatus.Approved || r.Status == RentalStatus.Pending))
            .OrderBy(r => r.StartDate).ToListAsync();
        ViewBag.PendingRequests = await db.ParkingRentals.CountAsync(r => r.ParkingLot.UnitId == unitId && r.Status == RentalStatus.Pending);
        return View();
    }

    // Only residents of the lot's unit can offer it for rent (BR-16).
    [Authorize(Roles = Roles.Resident), HttpPost]
    public async Task<IActionResult> Offer(ParkingOfferVM vm)
    {
        var lot = await db.ParkingLots.FirstOrDefaultAsync(p => p.ParkingLotId == vm.ParkingLotId && p.UnitId == CurrentUnitId);
        if (lot == null) return NotFound();
        if (!ModelState.IsValid) { Error("Monthly price must be between RM 1 and RM 1000."); return RedirectToAction(nameof(Mine)); }
        if (lot.Status != "Assigned" || lot.Type != "Resident") { Error("This lot cannot be offered for rent right now."); return RedirectToAction(nameof(Mine)); }

        lot.IsForRent = true;
        lot.MonthlyPrice = vm.MonthlyPrice;
        await db.SaveChangesAsync();
        Success($"Lot {lot.Zone}-{lot.LotNo} is offered for RM {vm.MonthlyPrice:N2} a month.");
        return RedirectToAction(nameof(Mine));
    }

    [Authorize(Roles = Roles.Resident), HttpPost]
    public async Task<IActionResult> Withdraw(int id)
    {
        var lot = await db.ParkingLots.FirstOrDefaultAsync(p => p.ParkingLotId == id && p.UnitId == CurrentUnitId);
        if (lot == null) return NotFound();
        lot.IsForRent = false;

        // Pending requests for a withdrawn lot are rejected; existing rentals continue.
        var pending = await db.ParkingRentals.Where(r => r.ParkingLotId == id && r.Status == RentalStatus.Pending).ToListAsync();
        pending.ForEach(r => r.Status = RentalStatus.Rejected);
        await db.SaveChangesAsync();
        foreach (var r in pending) await notify.ToUserAsync(r.RenterId, "Parking request rejected", $"Lot {lot.Zone}-{lot.LotNo} is no longer offered for rent.", "/Parking/MyRentals");

        Success($"Lot {lot.Zone}-{lot.LotNo} is no longer offered for rent.");
        return RedirectToAction(nameof(Mine));
    }

    // ================= Resident: browse and request (FR-9.2, FR-9.3) =================

    [Authorize(Roles = Roles.Resident)]
    public async Task<IActionResult> ForRent(string? zone, decimal? maxPrice)
    {
        int? unitId = CurrentUnitId;
        var query = db.ParkingLots.Include(p => p.Unit)
            .Include(p => p.Rentals.Where(r => (r.Status == RentalStatus.Approved || r.Status == RentalStatus.Active) && r.EndDate >= Today))
            .Where(p => p.IsForRent && p.Status == "Assigned" && p.UnitId != unitId);
        if (!string.IsNullOrEmpty(zone)) query = query.Where(p => p.Zone == zone);
        if (maxPrice != null) query = query.Where(p => p.MonthlyPrice <= maxPrice);
        ViewBag.Zone = zone; ViewBag.MaxPrice = maxPrice;
        ViewBag.Zones = await db.ParkingLots.Where(p => p.IsForRent).Select(p => p.Zone).Distinct().OrderBy(z => z).ToListAsync();
        return View(await query.OrderBy(p => p.MonthlyPrice).ToListAsync());
    }

    private async Task<RentPageVM?> RentPageAsync(int id, RentalRequestVM form)
    {
        var lot = await db.ParkingLots.Include(p => p.Unit).FirstOrDefaultAsync(p => p.ParkingLotId == id && p.IsForRent && p.Status == "Assigned");
        if (lot == null || lot.UnitId == CurrentUnitId) return null;
        return new RentPageVM
        {
            Lot = lot, Form = form,
            Booked = await db.ParkingRentals.Where(r => r.ParkingLotId == id && HoldingStatuses.Contains(r.Status) && r.EndDate >= Today).OrderBy(r => r.StartDate).ToListAsync()
        };
    }

    [Authorize(Roles = Roles.Resident)]
    public async Task<IActionResult> Rent(int id)
    {
        var page = await RentPageAsync(id, new RentalRequestVM { ParkingLotId = id, StartDate = Today.AddDays(1), EndDate = Today.AddDays(30) });
        return page == null ? NotFound() : View(page);
    }

    [Authorize(Roles = Roles.Resident), HttpPost]
    public async Task<IActionResult> Rent(RentalRequestVM vm)
    {
        var page = await RentPageAsync(vm.ParkingLotId, vm);
        if (page == null) return NotFound();

        if (ModelState.IsValid)
        {
            // The period must not overlap another rental of the same lot (custom validation).
            bool overlap = await db.ParkingRentals.AnyAsync(r => r.ParkingLotId == vm.ParkingLotId
                && (HoldingStatuses.Contains(r.Status) || (r.Status == RentalStatus.Pending && r.RenterId == CurrentUserId))
                && r.StartDate <= vm.EndDate && vm.StartDate <= r.EndDate);
            if (overlap) ModelState.AddModelError("", "This period overlaps another rental of the lot. Please choose different dates.");
            if (vm.EndDate!.Value.DayNumber - vm.StartDate!.Value.DayNumber + 1 > MaxRentalDays)
                ModelState.AddModelError(nameof(vm.EndDate), $"A rental can be at most {MaxRentalMonths} months ({MaxRentalDays} days). Choose an end date on or before {vm.StartDate.Value.AddDays(MaxRentalDays - 1):dd MMM yyyy}.");
        }
        if (!ModelState.IsValid) return View(page);

        var rental = new ParkingRental { ParkingLotId = vm.ParkingLotId, RenterId = CurrentUserId, StartDate = vm.StartDate!.Value, EndDate = vm.EndDate!.Value, Status = RentalStatus.Pending };
        db.ParkingRentals.Add(rental);
        await db.SaveChangesAsync();

        var owner = await db.Users.FirstOrDefaultAsync(u => u.UnitId == page.Lot.UnitId && u.ResidentType == "Owner" && u.Status == "Active");
        if (owner != null) await notify.ToUserAsync(owner.UserId, "New parking rental request", $"Lot {page.Lot.Zone}-{page.Lot.LotNo}: {rental.StartDate:dd MMM} to {rental.EndDate:dd MMM}", "/Parking/Requests");
        Success("Rental request sent. The owner of the lot will approve or reject it.");
        return RedirectToAction(nameof(MyRentals));
    }

    // FR-9.6: renter history.
    [Authorize(Roles = Roles.Resident)]
    public async Task<IActionResult> MyRentals(int page = 1) =>
        View(await PagedList<ParkingRental>.CreateAsync(db.ParkingRentals.Include(r => r.ParkingLot).ThenInclude(p => p.Unit).Include(r => r.Invoices)
            .Where(r => r.RenterId == CurrentUserId).OrderByDescending(r => r.StartDate), page));

    // ================= Owner: approve or reject (FR-9.4, FR-9.5, FR-9.6) =================

    [Authorize(Roles = Roles.Resident)]
    public async Task<IActionResult> Requests(int page = 1)
    {
        int? unitId = CurrentUnitId;
        ViewBag.IsOwner = User.IsOwner();
        return View(await PagedList<ParkingRental>.CreateAsync(db.ParkingRentals.Include(r => r.ParkingLot).Include(r => r.Renter).ThenInclude(u => u.Unit)
            .Where(r => r.ParkingLot.UnitId == unitId)
            .OrderBy(r => r.Status == RentalStatus.Pending ? 0 : 1).ThenByDescending(r => r.StartDate), page));
    }

    // Only the owner of the lot's unit decides.
    private Task<ParkingRental?> OwnedRentalAsync(int id) => db.ParkingRentals.Include(r => r.ParkingLot).Include(r => r.Renter)
        .FirstOrDefaultAsync(r => r.ParkingRentalId == id && r.ParkingLot.UnitId == CurrentUnitId);

    [Authorize(Roles = Roles.Resident), HttpPost]
    public async Task<IActionResult> Approve(int id)
    {
        if (!User.IsOwner()) { Error("Only the unit owner can approve rental requests."); return RedirectToAction(nameof(Requests)); }
        var r = await OwnedRentalAsync(id);
        if (r == null) return NotFound();
        if (!StatusFlow.CanMoveRental(r.Status, RentalStatus.Approved)) { Error("Only pending requests can be approved."); return RedirectToAction(nameof(Requests)); }
        if (r.EndDate < Today) { Error("This request's period has already passed."); return RedirectToAction(nameof(Requests)); }

        bool overlap = await db.ParkingRentals.AnyAsync(x => x.ParkingLotId == r.ParkingLotId && x.ParkingRentalId != r.ParkingRentalId
            && HoldingStatuses.Contains(x.Status) && x.StartDate <= r.EndDate && r.StartDate <= x.EndDate);
        if (overlap) { Error("This period overlaps a rental you already approved. Reject this request instead."); return RedirectToAction(nameof(Requests)); }
        if (r.Renter.UnitId == null || r.ParkingLot.MonthlyPrice == null) { Error("This request cannot be approved."); return RedirectToAction(nameof(Requests)); }

        r.Status = RentalStatus.Approved;
        await db.SaveChangesAsync();

        // FR-9.5: invoice for the renter. Due before the rental starts, at most 7 days from today.
        decimal amount = r.ParkingLot.MonthlyPrice.Value * Months(r.StartDate, r.EndDate);
        var due = Today.AddDays(7);
        if (r.StartDate < due) due = r.StartDate < Today ? Today : r.StartDate;
        await invoices.CreateAsync("Parking", r.Renter.UnitId.Value, r.RenterId, amount, due, rentalId: r.ParkingRentalId);

        await notify.ToUserAsync(r.RenterId, "Parking request approved", $"Lot {r.ParkingLot.Zone}-{r.ParkingLot.LotNo}. Please pay RM {amount:N2} to activate it.", "/Parking/MyRentals");
        Success($"Request approved. An invoice of RM {amount:N2} was sent to {r.Renter.Name}.");
        return RedirectToAction(nameof(Requests));
    }

    [Authorize(Roles = Roles.Resident), HttpPost]
    public async Task<IActionResult> Reject(int id)
    {
        if (!User.IsOwner()) { Error("Only the unit owner can reject rental requests."); return RedirectToAction(nameof(Requests)); }
        var r = await OwnedRentalAsync(id);
        if (r == null) return NotFound();
        if (!StatusFlow.CanMoveRental(r.Status, RentalStatus.Rejected)) { Error("Only pending requests can be rejected."); return RedirectToAction(nameof(Requests)); }

        r.Status = RentalStatus.Rejected;
        await db.SaveChangesAsync();
        await notify.ToUserAsync(r.RenterId, "Parking request rejected", $"Lot {r.ParkingLot.Zone}-{r.ParkingLot.LotNo}", "/Parking/MyRentals");
        Success("Request rejected.");
        return RedirectToAction(nameof(Requests));
    }
}
