using CondoCare.Models;
using CondoCare.Services;
using CondoCare.ViewModels.Community;
using CondoCare.ViewModels.Shared;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CondoCare.Controllers;

// Module 6: Community board (PIC: Heng). Only the post owner can edit, close or delete a post (BR-19).
[Authorize(Roles = Roles.Resident + "," + Roles.Admin)]
public class CommunityController(CondoCareContext db, UploadService uploads) : BaseController
{
    private const string PhotoFolder = "posts";

    // Board layouts a resident can pick: feed (Facebook-style), grid (Instagram-style), market (product cards).
    private static readonly string[] BoardViews = ["feed", "grid", "market"];
    private const string ViewCookie = "cc-community-view";

    // FR-6.2: browse and search by type, keyword and status. Hidden posts are not listed.
    [Authorize(Roles = Roles.Resident)]
    public async Task<IActionResult> Index(string? type, string? search, string status = "Open", string? view = null, int page = 1)
    {
        // Remember the chosen layout in this browser; default to the feed.
        if (view != null && BoardViews.Contains(view))
            Response.Cookies.Append(ViewCookie, view, new CookieOptions { Expires = DateTimeOffset.Now.AddYears(1), HttpOnly = true, SameSite = SameSiteMode.Lax, IsEssential = true });
        else
            view = Request.Cookies[ViewCookie] is string saved && BoardViews.Contains(saved) ? saved : "feed";

        var query = db.CommunityPosts.Include(p => p.User).ThenInclude(u => u.Unit)
            .Include(p => p.Comments).ThenInclude(c => c.User)
            .Where(p => p.Status != "Hidden");
        if (!string.IsNullOrEmpty(type)) query = query.Where(p => p.Type == type);
        if (status is "Open" or "Closed") query = query.Where(p => p.Status == status);
        if (!string.IsNullOrWhiteSpace(search)) query = query.Where(p => p.Title.Contains(search) || p.Description.Contains(search));
        ViewBag.Type = type; ViewBag.Search = search; ViewBag.Status = status; ViewBag.View = view;
        return View(await PagedList<CommunityPost>.CreateAsync(query.OrderByDescending(p => p.CreatedAt), page, 9));
    }

    [Authorize(Roles = Roles.Resident)]
    public async Task<IActionResult> Mine(int page = 1) =>
        View(await PagedList<CommunityPost>.CreateAsync(db.CommunityPosts.Include(p => p.Comments)
            .Where(p => p.UserId == CurrentUserId).OrderByDescending(p => p.CreatedAt), page));

    public async Task<IActionResult> Details(int id)
    {
        var post = await db.CommunityPosts.Include(p => p.User).ThenInclude(u => u.Unit)
            .Include(p => p.Comments).ThenInclude(c => c.User)
            .FirstOrDefaultAsync(p => p.CommunityPostId == id);
        // A hidden post is visible only to its owner and the admin.
        if (post == null || (post.Status == "Hidden" && post.UserId != CurrentUserId && !User.IsInRole(Roles.Admin))) return NotFound();
        return View(new PostDetailsVM { Post = post, Comment = new CommentVM { CommunityPostId = id } });
    }

    // ---------- Create, edit, close, delete (FR-6.1, FR-6.4) ----------

    [Authorize(Roles = Roles.Resident)]
    public IActionResult Create(string? type) =>
        View("Edit", new CommunityPostVM { Type = type != null && Lists.PostTypes.Contains(type) ? type : "Sell" });

    private static void CleanPrice(CommunityPostVM vm)
    {
        // Price is only for Sell posts.
        if (vm.Type != "Sell") vm.Price = null;
    }

    [Authorize(Roles = Roles.Resident), HttpPost]
    public async Task<IActionResult> Create(CommunityPostVM vm)
    {
        CleanPrice(vm);
        if (!ModelState.IsValid) return View("Edit", vm);

        var post = new CommunityPost
        {
            Type = vm.Type, Title = vm.Title.Trim(), Description = vm.Description.Trim(), Price = vm.Price,
            Status = "Open", CreatedAt = DateTime.Now, UserId = CurrentUserId,
            PhotoFileName = vm.Photo != null ? await uploads.SaveAsync(vm.Photo, PhotoFolder) : null
        };
        db.CommunityPosts.Add(post);
        await db.SaveChangesAsync();
        Success("Your post is now on the community board.");
        return RedirectToAction(nameof(Details), new { id = post.CommunityPostId });
    }

    private Task<CommunityPost?> OwnPostAsync(int id) =>
        db.CommunityPosts.FirstOrDefaultAsync(p => p.CommunityPostId == id && p.UserId == CurrentUserId);

    [Authorize(Roles = Roles.Resident)]
    public async Task<IActionResult> Edit(int id)
    {
        var p = await OwnPostAsync(id);
        if (p == null) return NotFound();
        return View(new CommunityPostVM { CommunityPostId = p.CommunityPostId, Type = p.Type, Title = p.Title, Description = p.Description, Price = p.Price, PhotoFileName = p.PhotoFileName });
    }

    [Authorize(Roles = Roles.Resident), HttpPost]
    public async Task<IActionResult> Edit(int id, CommunityPostVM vm)
    {
        var p = await OwnPostAsync(id);
        if (p == null) return NotFound();
        vm.CommunityPostId = id; vm.PhotoFileName = p.PhotoFileName;
        CleanPrice(vm);
        if (!ModelState.IsValid) return View(vm);

        p.Type = vm.Type; p.Title = vm.Title.Trim(); p.Description = vm.Description.Trim(); p.Price = vm.Price;
        if (vm.Photo != null || vm.RemovePhoto)
        {
            uploads.Delete(p.PhotoFileName, PhotoFolder);
            p.PhotoFileName = vm.Photo != null ? await uploads.SaveAsync(vm.Photo, PhotoFolder) : null;
        }
        await db.SaveChangesAsync();
        Success("Post updated.");
        return RedirectToAction(nameof(Details), new { id });
    }

    // Close (sold, given away or fulfilled) or reopen.
    [Authorize(Roles = Roles.Resident), HttpPost]
    public async Task<IActionResult> Close(int id)
    {
        var p = await OwnPostAsync(id);
        if (p == null) return NotFound();
        if (p.Status == "Hidden") { Error("This post was hidden by the management office."); return RedirectToAction(nameof(Details), new { id }); }
        p.Status = p.Status == "Open" ? "Closed" : "Open";
        await db.SaveChangesAsync();
        Success(p.Status == "Closed" ? "Post marked as closed." : "Post reopened.");
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> Delete(int id)
    {
        bool admin = User.IsInRole(Roles.Admin);
        var p = await db.CommunityPosts.Include(x => x.Comments)
            .FirstOrDefaultAsync(x => x.CommunityPostId == id && (admin || x.UserId == CurrentUserId));
        if (p == null) return NotFound();

        db.CommunityComments.RemoveRange(p.Comments);
        db.CommunityPosts.Remove(p);
        await db.SaveChangesAsync();
        uploads.Delete(p.PhotoFileName, PhotoFolder);
        Success("Post deleted.");
        return admin ? RedirectToAction(nameof(Manage)) : RedirectToAction(nameof(Mine));
    }

    // ---------- Comments (FR-6.3, FR-6.5) ----------

    // returnUrl is set when commenting from the feed, so the resident goes back to that post in the feed.
    [Authorize(Roles = Roles.Resident), HttpPost]
    public async Task<IActionResult> Comment(CommentVM vm, string? returnUrl)
    {
        var p = await db.CommunityPosts.FindAsync(vm.CommunityPostId);
        if (p == null) return NotFound();
        bool fromFeed = !string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl);
        IActionResult Back(string detailsAnchor = "") => fromFeed
            ? Redirect(returnUrl + "#post-" + p.CommunityPostId)
            : Redirect(Url.Action(nameof(Details), new { id = p.CommunityPostId }) + detailsAnchor);

        if (p.Status != "Open") { Error("You cannot comment on a closed or hidden post."); return Back(); }
        if (!ModelState.IsValid) { Error(ModelState.Values.SelectMany(v => v.Errors).First().ErrorMessage); return Back(); }

        db.CommunityComments.Add(new CommunityComment { CommunityPostId = p.CommunityPostId, UserId = CurrentUserId, Text = vm.Text.Trim(), CreatedAt = DateTime.Now });
        await db.SaveChangesAsync();
        if (fromFeed) Success("Comment posted.");
        return Back("#comments");
    }

    // The admin deletes any comment; residents delete their own.
    // returnUrl is set when deleting from the feed, so the resident goes back to that post in the feed.
    [HttpPost]
    public async Task<IActionResult> DeleteComment(int id, string? returnUrl)
    {
        var c = await db.CommunityComments.FirstOrDefaultAsync(x => x.CommunityCommentId == id && (User.IsInRole(Roles.Admin) || x.UserId == CurrentUserId));
        if (c == null) return NotFound();
        db.CommunityComments.Remove(c);
        await db.SaveChangesAsync();
        Success("Comment deleted.");
        return !string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)
            ? Redirect(returnUrl + "#post-" + c.CommunityPostId)
            : Redirect(Url.Action(nameof(Details), new { id = c.CommunityPostId }) + "#comments");
    }

    // ---------- Moderation (FR-6.5) ----------

    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Manage(string? type, string? status, string? search, int page = 1)
    {
        var query = db.CommunityPosts.Include(p => p.User).ThenInclude(u => u.Unit).Include(p => p.Comments).AsQueryable();
        if (!string.IsNullOrEmpty(type)) query = query.Where(p => p.Type == type);
        if (!string.IsNullOrEmpty(status)) query = query.Where(p => p.Status == status);
        if (!string.IsNullOrWhiteSpace(search)) query = query.Where(p => p.Title.Contains(search) || p.Description.Contains(search) || p.User.Name.Contains(search));
        ViewBag.Type = type; ViewBag.Status = status; ViewBag.Search = search;
        return View(await PagedList<CommunityPost>.CreateAsync(query.OrderByDescending(p => p.CreatedAt), page, 15));
    }

    [Authorize(Roles = Roles.Admin), HttpPost]
    public async Task<IActionResult> Hide(int id)
    {
        var p = await db.CommunityPosts.FindAsync(id);
        if (p == null) return NotFound();
        p.Status = p.Status == "Hidden" ? "Open" : "Hidden";
        await db.SaveChangesAsync();
        Success(p.Status == "Hidden" ? "Post hidden from the community board." : "Post is visible again.");
        return RedirectToAction(nameof(Manage));
    }
}
