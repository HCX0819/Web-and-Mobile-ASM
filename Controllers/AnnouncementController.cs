using CondoCare.Models;
using CondoCare.ViewModels.Admin;
using CondoCare.ViewModels.Shared;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CondoCare.Controllers;

// Module 3: Announcements (PIC: Gan). Residents see only published announcements (BR-14).
public class AnnouncementController(CondoCareContext db) : BaseController
{
    // FR-3.3: published announcements, newest first, with paging and a category filter.
    public async Task<IActionResult> Index(string? category, int page = 1)
    {
        var now = DateTime.Now;
        var query = db.Announcements.Include(a => a.Author).Where(a => a.PublishAt <= now);
        if (!string.IsNullOrEmpty(category)) query = query.Where(a => a.Category == category);
        ViewBag.Category = category;
        return View(await PagedList<Announcement>.CreateAsync(query.OrderByDescending(a => a.PublishAt), page, 6));
    }

    public async Task<IActionResult> Details(int id)
    {
        var a = await db.Announcements.Include(x => x.Author).FirstOrDefaultAsync(x => x.AnnouncementId == id);
        // A scheduled announcement is hidden from everyone except the admin until it is published.
        if (a == null || (a.PublishAt > DateTime.Now && !User.IsInRole(Roles.Admin))) return NotFound();
        return View(a);
    }

    // ---------- Admin (FR-3.1, FR-3.2) ----------

    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Manage(string? search, string? category, int page = 1)
    {
        var query = db.Announcements.Include(a => a.Author).AsQueryable();
        if (!string.IsNullOrWhiteSpace(search)) query = query.Where(a => a.Title.Contains(search) || a.Content.Contains(search));
        if (!string.IsNullOrEmpty(category)) query = query.Where(a => a.Category == category);
        ViewBag.Search = search; ViewBag.Category = category;
        return View(await PagedList<Announcement>.CreateAsync(query.OrderByDescending(a => a.PublishAt), page));
    }

    [Authorize(Roles = Roles.Admin)]
    public IActionResult Create() => View("Edit", new AnnouncementVM { PublishAt = DateTime.Now.AddMinutes(1).AddSeconds(-DateTime.Now.Second) });

    [Authorize(Roles = Roles.Admin), HttpPost]
    public async Task<IActionResult> Create(AnnouncementVM vm)
    {
        // Publish date cannot be in the past when creating (1 minute tolerance for form filling).
        if (vm.PublishAt < DateTime.Now.AddMinutes(-1))
            ModelState.AddModelError(nameof(vm.PublishAt), "Publish date and time cannot be in the past.");
        if (!ModelState.IsValid) return View("Edit", vm);

        var a = new Announcement { Title = vm.Title.Trim(), Content = vm.Content.Trim(), Category = vm.Category, PublishAt = vm.PublishAt!.Value, AuthorId = CurrentUserId };
        db.Announcements.Add(a);
        await db.SaveChangesAsync();
        Success(a.PublishAt > DateTime.Now ? $"Announcement scheduled for {a.PublishAt:dd MMM yyyy, h:mm tt}." : "Announcement published.");
        return RedirectToAction(nameof(Manage));
    }

    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Edit(int id)
    {
        var a = await db.Announcements.FindAsync(id);
        if (a == null) return NotFound();
        return View(new AnnouncementVM { AnnouncementId = a.AnnouncementId, Title = a.Title, Content = a.Content, Category = a.Category, PublishAt = a.PublishAt });
    }

    [Authorize(Roles = Roles.Admin), HttpPost]
    public async Task<IActionResult> Edit(int id, AnnouncementVM vm)
    {
        var a = await db.Announcements.FindAsync(id);
        if (a == null) return NotFound();
        vm.AnnouncementId = id;
        if (!ModelState.IsValid) return View(vm);

        a.Title = vm.Title.Trim(); a.Content = vm.Content.Trim(); a.Category = vm.Category; a.PublishAt = vm.PublishAt!.Value;
        await db.SaveChangesAsync();
        Success("Announcement updated.");
        return RedirectToAction(nameof(Manage));
    }

    [Authorize(Roles = Roles.Admin), HttpPost]
    public async Task<IActionResult> Delete(int id)
    {
        var a = await db.Announcements.FindAsync(id);
        if (a == null) return NotFound();
        db.Announcements.Remove(a);
        await db.SaveChangesAsync();
        Success("Announcement deleted.");
        return RedirectToAction(nameof(Manage));
    }
}
