using EduHub.Data;
using EduHub.Data.Entities;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using System.Data;
namespace EduHub.Services.Paths;
public sealed record PathStep(int Id, string Title, string Description, int Seconds, int Lessons, decimal Price, bool HasAccess, bool Complete);
public sealed record PathCard(int Id, string Title, string Description, string Track, string Role, string Skills, CourseLevel Level, IReadOnlyList<PathStep> Steps, bool Joined, bool Saved)
{
    public int Completed => Steps.Count(x => x.Complete);
    public int Percent => Steps.Count == 0 ? 0 : Completed * 100 / Steps.Count;
    public long Seconds => Steps.Sum(x => (long)x.Seconds);
    public PathStep? Next => Steps.FirstOrDefault(x => !x.Complete);
}
public sealed record PathPage(IReadOnlyList<PathCard> Paths, PathCard? Continue, IReadOnlyList<string> Tracks, int Total, int Page, string Q, string Track, CourseLevel? Level, string Duration, string Tab);
public sealed class PathEdit
{
    public int Id { get; set; }
    [Required, StringLength(160)] public string Title { get; set; } = "";
    [Required, StringLength(2000)] public string Description { get; set; } = "";
    [Required, StringLength(100)] public string Track { get; set; } = "";
    [StringLength(160)] public string? TargetRole { get; set; } = "";
    [StringLength(1000)] public string? Skills { get; set; } = "";
    public CourseLevel Level { get; set; }
    [Required, StringLength(500)] public string CourseIds { get; set; } = "";
    public bool IsPublished { get; set; }
}
public sealed class LearningPathService(ApplicationDbContext db)
{
    private IQueryable<Course> Available() => db.Courses.AsNoTracking().Where(c => !c.IsDeleted && c.Status == CourseStatus.Published && c.InstructorProfile.User.IsActive && c.InstructorProfile.ApprovalStatus == InstructorApprovalStatus.Approved);
    // Read unfiltered link IDs only, not hidden course metadata. Any unavailable step hides the path as a whole.
    private IQueryable<LearningPath> Visible()
    {
        var available = Available();
        var links = db.Set<LearningPathCourse>().IgnoreQueryFilters();
        return db.Set<LearningPath>().AsNoTracking().Where(p => p.IsPublished && links.Any(c => c.LearningPathId == p.Id) &&
            !links.Any(c => c.LearningPathId == p.Id && !available.Any(a => a.CourseId == c.CourseId)));
    }
    private async Task<List<PathCard>> Cards(IQueryable<LearningPath> query, int? student, CancellationToken ct)
    {
        var paths = await query.ToListAsync(ct);
        var ids = paths.Select(p => p.Id).ToArray();
        var links = await db.Set<LearningPathCourse>().IgnoreQueryFilters().AsNoTracking().Where(x => ids.Contains(x.LearningPathId)).OrderBy(x => x.SortOrder).Select(x => new { x.LearningPathId, x.CourseId }).ToListAsync(ct);
        var courseIds = links.Select(x => x.CourseId).Distinct().ToArray();
        var courses = await Available().Where(c => courseIds.Contains(c.CourseId)).Select(c => new { c.CourseId, c.Title, c.Description, c.Price, Seconds = c.Sections.SelectMany(s => s.Lessons).Sum(l => (int?)l.DurationSeconds) ?? 0, Lessons = c.Sections.SelectMany(s => s.Lessons).Count() }).ToListAsync(ct);
        var access = await db.Enrollments.AsNoTracking().Where(e => student.HasValue && e.StudentId == student && courseIds.Contains(e.CourseId) && (e.Status == EnrollmentStatus.Active || e.Status == EnrollmentStatus.Completed)).Select(e => new { e.CourseId, e.Status }).ToListAsync(ct);
        var memberships = await db.Set<StudentLearningPath>().AsNoTracking().Where(s => student.HasValue && s.StudentId == student && ids.Contains(s.LearningPathId)).ToListAsync(ct);
        var result = new List<PathCard>();
        foreach(var path in paths)
        {
            var steps = new List<PathStep>();
            var pathLinks = links.Where(x => x.LearningPathId == path.Id).ToList();
            foreach(var link in pathLinks)
            {
                var c = courses.FirstOrDefault(x => x.CourseId == link.CourseId);
                if(c is null) break;
                var e = access.FirstOrDefault(x => x.CourseId == c.CourseId);
                steps.Add(new(c.CourseId,c.Title,c.Description,c.Seconds,c.Lessons,c.Price,e is not null,e?.Status == EnrollmentStatus.Completed));
            }
            if(steps.Count == 0 || steps.Count != pathLinks.Count) continue;
            var m = memberships.FirstOrDefault(x => x.LearningPathId == path.Id);
            result.Add(new(path.Id,path.Title,path.Description,path.Track,path.TargetRole,path.Skills,path.Level,steps,m?.JoinedAtUtc != null,m?.IsSaved == true));
        }
        return result;
    }
    public async Task<PathPage> BrowseAsync(int? student, string? q = null, string? track = null, CourseLevel? level = null, string? duration = null, string? tab = null, int page = 1, CancellationToken ct = default)
    {
        q = (q ?? "").Trim(); if(q.Length > 100) q = q[..100];
        track = (track ?? "").Trim(); if(track.Length > 100) track = track[..100];
        tab = tab is "mine" or "saved" ? tab : "all";
        duration = duration is "short" or "medium" or "long" ? duration : "all";
        if(level.HasValue && !Enum.IsDefined(level.Value)) level = null;
        var visible = Visible();
        var tracks = await visible.Select(p => p.Track).Distinct().OrderBy(x => x).ToListAsync(ct);
        var joined = await Cards(visible.Where(p => db.Set<StudentLearningPath>().Any(m => student.HasValue && m.StudentId == student && m.LearningPathId == p.Id && m.JoinedAtUtc != null)).OrderBy(p => p.Id), student, ct);
        var query = visible;
        if(q.Length > 0) query = query.Where(p => p.Title.Contains(q) || p.Description.Contains(q) || p.Skills.Contains(q));
        if(track.Length > 0) query = query.Where(p => p.Track == track);
        if(level.HasValue) query = query.Where(p => p.Level == level.Value);
        if(tab == "mine") query = query.Where(p => db.Set<StudentLearningPath>().Any(m => student.HasValue && m.StudentId == student && m.LearningPathId == p.Id && m.JoinedAtUtc != null));
        if(tab == "saved") query = query.Where(p => db.Set<StudentLearningPath>().Any(m => student.HasValue && m.StudentId == student && m.LearningPathId == p.Id && m.IsSaved));
        var cards = await Cards(query.OrderBy(p => p.Title).ThenBy(p => p.Id), student, ct);
        cards = cards.Where(p => duration == "all" || (duration == "short" && p.Seconds < 72000) || (duration == "medium" && p.Seconds >= 72000 && p.Seconds <= 144000) || (duration == "long" && p.Seconds > 144000)).ToList();
        page = Math.Clamp(page,1,Math.Max(1,(cards.Count+5)/6));
        return new(cards.Skip((page-1)*6).Take(6).ToList(),joined.FirstOrDefault(x => x.Next != null),tracks,cards.Count,page,q,track,level,duration,tab);
    }
    public async Task<PathCard?> GetAsync(int id,int? student,CancellationToken ct = default) => (await Cards(Visible().Where(p => p.Id == id),student,ct)).SingleOrDefault();
    public Task<bool> MembershipAsync(int id,int student,bool join,CancellationToken ct = default) => ChangeMembershipAsync(id,student,join,null,ct);
    public Task<bool> SetSavedAsync(int id,int student,bool saved,CancellationToken ct = default) => ChangeMembershipAsync(id,student,false,saved,ct);
    private async Task<bool> ChangeMembershipAsync(int id,int student,bool join,bool? saved,CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        if(!await Visible().AnyAsync(p => p.Id == id,ct) || !await db.StudentProfiles.AnyAsync(s => s.StudentId == student && s.User.IsActive,ct)) return false;
        var m = await db.Set<StudentLearningPath>().SingleOrDefaultAsync(s => s.StudentId == student && s.LearningPathId == id,ct);
        if(m is null) { m = new() { StudentId = student, LearningPathId = id }; db.Add(m); }
        if(join) m.JoinedAtUtc ??= DateTime.UtcNow;
        if(saved.HasValue) m.IsSaved = saved.Value;
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); return true;
    }
    public Task<List<LearningPath>> AdminListAsync(CancellationToken ct) => db.Set<LearningPath>().AsNoTracking().OrderBy(p => p.Title).ToListAsync(ct);
    public Task<List<AdminCourseChoice>> ChoicesAsync(CancellationToken ct) => Available().OrderBy(c => c.Title).Select(c => new AdminCourseChoice(c.CourseId,c.Title)).ToListAsync(ct);
    public async Task<PathEdit?> EditAsync(int id,CancellationToken ct)
    {
        if(id == 0) return new();
        var p = await db.Set<LearningPath>().AsNoTracking().SingleOrDefaultAsync(x => x.Id == id,ct); if(p is null) return null;
        var ids = await db.Set<LearningPathCourse>().IgnoreQueryFilters().Where(x => x.LearningPathId == id).OrderBy(x => x.SortOrder).Select(x => x.CourseId).ToListAsync(ct);
        return new(){ Id=p.Id,Title=p.Title,Description=p.Description,Track=p.Track,TargetRole=p.TargetRole,Skills=p.Skills,Level=p.Level,IsPublished=p.IsPublished,CourseIds=string.Join(",",ids) };
    }
    public async Task<string?> SaveAsync(PathEdit edit,CancellationToken ct)
    {
        var validation = new List<ValidationResult>();
        if(!Validator.TryValidateObject(edit,new ValidationContext(edit),validation,true)) return "Check the required fields and their lengths.";
        if(string.IsNullOrWhiteSpace(edit.Title) || string.IsNullOrWhiteSpace(edit.Description) || string.IsNullOrWhiteSpace(edit.Track) || string.IsNullOrWhiteSpace(edit.CourseIds)) return "Title, description, track and courses are required.";
        var ids = new List<int>();
        foreach(var token in edit.CourseIds.Split(',',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries))
        { if(!int.TryParse(token,out var id) || id <= 0 || ids.Contains(id)) return "Use distinct valid course IDs in roadmap order."; ids.Add(id); }
        if(ids.Count is < 1 or > 30 || !Enum.IsDefined(edit.Level)) return "Choose 1–30 courses and a valid level.";
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        if(edit.IsPublished && await Available().CountAsync(c => ids.Contains(c.CourseId),ct) != ids.Count) return "All selected courses must be published and available.";
        if(await db.Courses.IgnoreQueryFilters().CountAsync(c => ids.Contains(c.CourseId),ct) != ids.Count) return "One or more courses do not exist.";
        var path = edit.Id == 0 ? new LearningPath() : await db.Set<LearningPath>().SingleOrDefaultAsync(p => p.Id == edit.Id,ct);
        if(path is null) return "Path not found.";
        if(edit.Id == 0) db.Add(path);
        else
        {
            var old = await db.Set<LearningPathCourse>().IgnoreQueryFilters().Where(c => c.LearningPathId == path.Id).OrderBy(c => c.SortOrder).ToListAsync(ct);
            // Keep an existing member's roadmap stable; make a new path to change its sequence.
            if(!old.Select(c => c.CourseId).SequenceEqual(ids))
            {
                if(await db.Set<StudentLearningPath>().AnyAsync(m => m.LearningPathId == path.Id && m.JoinedAtUtc != null,ct)) return "A joined path's sequence cannot change. Create a new path instead.";
                db.RemoveRange(old); await db.SaveChangesAsync(ct);
                old.Clear();
                for(int i=0;i<ids.Count;i++) db.Add(new LearningPathCourse { LearningPathId=path.Id,CourseId=ids[i],SortOrder=i+1 });
            }
        }
        path.Title=edit.Title.Trim(); path.Description=edit.Description.Trim(); path.Track=edit.Track.Trim(); path.TargetRole=(edit.TargetRole??"").Trim(); path.Skills=(edit.Skills??"").Trim(); path.Level=edit.Level; path.IsPublished=edit.IsPublished;
        if(edit.Id == 0) for(int i=0;i<ids.Count;i++) path.Courses.Add(new(){CourseId=ids[i],SortOrder=i+1});
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); return null;
    }
}
public sealed record AdminCourseChoice(int Id,string Title);
