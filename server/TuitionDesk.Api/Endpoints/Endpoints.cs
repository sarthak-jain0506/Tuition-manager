using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using TuitionDesk.Api.Data;
using TuitionDesk.Api.Models;
using TuitionDesk.Api.Services;

namespace TuitionDesk.Api.Endpoints;

public record LoginRequest(string Phone, string Password);
public record LanguageRequest(string Language);
public record StudentDto(
    int Id, string Name, string ClassName, string Subject, int? BatchId, string ParentName, string ParentPhone,
    decimal MonthlyFee, DateOnly JoinedOn, bool IsActive, Channel Channel, string MessageLanguage, bool RemindersOff, int Version);
public record BatchDto(int Id, string Name, TimeOnly StartTime, bool IsActive, int Version);
public record PaymentRequest(decimal Amount, PayMode Mode, DateOnly? PaidOn, Guid ClientId, bool SendReceipt);
public record PauseRequest(string Mode, DateOnly? Until, string? Note); // Mode: nextMonth | date | stop
public record AttendanceMark(int StudentId, bool Present);
public record AttendanceRequest(DateOnly Date, List<AttendanceMark> Marks);
public record PhraseRequest(string Phrase);
public record WhatsAppWebhook(string From, string Text);

public static class Endpoints
{
    private static string Who(ClaimsPrincipal u) => u.Identity?.Name ?? "Unknown";

    public static void MapAll(WebApplication app)
    {
        var api = app.MapGroup("/api");
        var auth = app.MapGroup("/api").RequireAuthorization();
        var admin = app.MapGroup("/api").RequireAuthorization("Admin");

        // ---------- Auth ----------
        api.MapPost("/auth/login", async (LoginRequest req, AppDbContext db, IConfiguration cfg) =>
        {
            var phone = Clock.NormalizePhone(req.Phone);
            var user = await db.Users.FirstOrDefaultAsync(u => u.Phone == phone);
            if (user is null || !BCrypt.Net.BCrypt.Verify(req.Password, user.PasswordHash)) return Results.Unauthorized();
            return Results.Ok(new { token = MakeToken(user, cfg), user = new { user.Id, user.Name, user.Role, user.Language } });
        });

        auth.MapGet("/me", async (ClaimsPrincipal u, AppDbContext db) =>
        {
            var id = int.Parse(u.FindFirstValue(ClaimTypes.NameIdentifier)!);
            var user = await db.Users.FindAsync(id);
            return user is null ? Results.NotFound() : Results.Ok(new { user.Id, user.Name, user.Role, user.Language });
        });

        auth.MapPut("/me/language", async (LanguageRequest req, ClaimsPrincipal u, AppDbContext db) =>
        {
            var user = await db.Users.FindAsync(int.Parse(u.FindFirstValue(ClaimTypes.NameIdentifier)!));
            if (user is null) return Results.NotFound();
            user.Language = req.Language == "en" ? "en" : "hi";
            await db.SaveChangesAsync();
            return Results.NoContent();
        });

        // ---------- Dashboard ----------
        auth.MapGet("/dashboard", async (AppDbContext db, IConfiguration cfg) =>
        {
            var today = Clock.TodayIst;
            var fees = await db.FeeRecords.Where(f => f.Year == today.Year && f.Month == today.Month).ToListAsync();
            var olderDue = await db.FeeRecords
                .Where(f => (f.Year * 12 + f.Month) < (today.Year * 12 + today.Month) && f.Status != FeeStatus.Paid)
                .SumAsync(f => f.Amount - f.PaidAmount);
            var startUtc = Clock.StartOfTodayUtc;
            var sentToday = await db.ReminderMessages.CountAsync(m => m.CreatedAt >= startUtc && m.FeeRecordIds != "");
            var batches = await db.Batches.Where(b => b.IsActive).OrderBy(b => b.StartTime)
                .Select(b => new { b.Id, b.Name, b.StartTime, Count = db.Students.Count(s => s.BatchId == b.Id && s.IsActive) })
                .ToListAsync();
            return Results.Ok(new
            {
                year = today.Year, month = today.Month,
                activeStudents = await db.Students.CountAsync(s => s.IsActive),
                collected = fees.Sum(f => f.PaidAmount),
                pending = fees.Sum(f => f.Amount - f.PaidAmount) + olderDue,
                paidCount = fees.Count(f => f.Status == FeeStatus.Paid),
                pendingCount = fees.Count(f => f.Status != FeeStatus.Paid),
                remindersSentToday = sentToday,
                dailyLimit = cfg.GetValue("Reminders:DailyLimit", 5),
                unreadNotifications = await db.Notifications.CountAsync(n => !n.Read),
                batches
            });
        });

        // ---------- Batches ----------
        auth.MapGet("/batches", async (AppDbContext db) =>
            await db.Batches.OrderBy(b => b.StartTime).Select(b => new BatchDto(b.Id, b.Name, b.StartTime, b.IsActive, b.Version)).ToListAsync());

        admin.MapPost("/batches", async (BatchDto dto, AppDbContext db, Sync sync, ClaimsPrincipal u) =>
        {
            var b = new Batch { Name = dto.Name, StartTime = dto.StartTime, IsActive = true };
            db.Batches.Add(b);
            await db.SaveChangesAsync();
            await sync.Changed("batches", Who(u), "Batch added", b.Name);
            return Results.Ok(new BatchDto(b.Id, b.Name, b.StartTime, b.IsActive, b.Version));
        });

        admin.MapPut("/batches/{id:int}", async (int id, BatchDto dto, AppDbContext db, Sync sync, ClaimsPrincipal u) =>
        {
            var b = await db.Batches.FindAsync(id);
            if (b is null) return Results.NotFound();
            if (b.Version != dto.Version) return Results.Conflict(new { message = "Changed by someone else. Refresh and try again." });
            b.Name = dto.Name; b.StartTime = dto.StartTime; b.IsActive = dto.IsActive; b.Version++;
            await db.SaveChangesAsync();
            await sync.Changed("batches", Who(u), "Batch updated", b.Name);
            return Results.Ok();
        });

        // ---------- Students ----------
        auth.MapGet("/students", async (AppDbContext db) =>
        {
            var today = Clock.TodayIst;
            var list = await db.Students.OrderBy(s => s.Name).ToListAsync();
            var dueByStudent = await db.FeeRecords.Where(f => f.Status != FeeStatus.Paid)
                .GroupBy(f => f.StudentId)
                .Select(g => new { StudentId = g.Key, Months = g.Count(), Due = g.Sum(f => f.Amount - f.PaidAmount) })
                .ToDictionaryAsync(x => x.StudentId);
            return list.Select(s => new
            {
                student = ToDto(s),
                dueMonths = dueByStudent.TryGetValue(s.Id, out var d) ? d.Months : 0,
                dueAmount = dueByStudent.TryGetValue(s.Id, out var d2) ? d2.Due : 0
            });
        });

        admin.MapPost("/students", async (StudentDto dto, AppDbContext db, Sync sync, ClaimsPrincipal u, FeeGenerator gen) =>
        {
            var s = new Student();
            Apply(s, dto);
            db.Students.Add(s);
            await db.SaveChangesAsync();
            await gen.GenerateFor(Clock.TodayIst, CancellationToken.None); // create this month's fee right away
            await sync.Changed("students", Who(u), "Student added", s.Name);
            return Results.Ok(ToDto(s));
        });

        admin.MapPut("/students/{id:int}", async (int id, StudentDto dto, AppDbContext db, Sync sync, ClaimsPrincipal u) =>
        {
            var s = await db.Students.FindAsync(id);
            if (s is null) return Results.NotFound();
            if (s.Version != dto.Version) return Results.Conflict(new { message = "Changed by someone else. Refresh and try again." });
            Apply(s, dto);
            s.Version++;
            await db.SaveChangesAsync();
            await sync.Changed("students", Who(u), "Student updated", s.Name);
            return Results.Ok(ToDto(s));
        });

        // ---------- Fees ----------
        auth.MapGet("/fees", async (int? year, int? month, bool? pendingOnly, AppDbContext db) =>
        {
            var q = db.FeeRecords.Include(f => f.Student).Include(f => f.Payments).AsQueryable();
            if (pendingOnly == true) q = q.Where(f => f.Status != FeeStatus.Paid);
            else
            {
                var t = Clock.TodayIst;
                var y = year ?? t.Year; var m = month ?? t.Month;
                q = q.Where(f => f.Year == y && f.Month == m);
            }
            var list = await q.OrderBy(f => f.Year).ThenBy(f => f.Month).ThenBy(f => f.Student!.Name).ToListAsync();
            return list.Select(f => new
            {
                f.Id, f.StudentId, studentName = f.Student!.Name, parentName = f.Student.ParentName,
                parentPhone = f.Student.ParentPhone, className = f.Student.ClassName, messageLanguage = f.Student.MessageLanguage,
                f.Year, f.Month, f.Amount, f.PaidAmount, f.Status, f.PausedUntil, f.PauseReason, f.PausedBy, f.PausedByName,
                remindersOff = f.Student.RemindersOff, f.RemindersSent, f.LastReminderAt, f.Version,
                payments = f.Payments.OrderBy(p => p.RecordedAt).Select(p => new { p.Amount, p.Mode, p.PaidOn, p.RecordedBy, p.RecordedAt })
            });
        });

        auth.MapPost("/fees/{id:int}/payments", async (int id, PaymentRequest req, AppDbContext db, Sync sync,
            ClaimsPrincipal u, IConfiguration cfg) =>
        {
            // Same ClientId twice (offline queue replay) → already recorded, nothing to do.
            if (await db.Payments.AnyAsync(p => p.ClientId == req.ClientId)) return Results.Ok(new { duplicate = true });

            var fee = await db.FeeRecords.Include(f => f.Student).FirstOrDefaultAsync(f => f.Id == id);
            if (fee is null) return Results.NotFound();
            if (req.Amount == 0) return Results.BadRequest(new { message = "Amount required" });

            db.Payments.Add(new Payment
            {
                FeeRecordId = id, Amount = req.Amount, Mode = req.Mode, PaidOn = req.PaidOn ?? Clock.TodayIst,
                RecordedBy = Who(u), RecordedAt = DateTime.UtcNow, ClientId = req.ClientId
            });
            fee.PaidAmount += req.Amount;
            fee.Status = fee.PaidAmount >= fee.Amount ? FeeStatus.Paid : fee.PaidAmount > 0 ? FeeStatus.Partial : FeeStatus.Pending;
            if (fee.Status == FeeStatus.Paid) { fee.PausedUntil = null; fee.PauseReason = null; fee.PausedBy = null; fee.PausedByName = null; }
            fee.Version++;
            await db.SaveChangesAsync();
            await sync.Changed("fees", Who(u), "Payment recorded", $"{fee.Student!.Name} ₹{req.Amount}");

            if (req.SendReceipt && req.Amount > 0)
            {
                var s = fee.Student;
                var text = MessageText.Receipt(s.MessageLanguage, s.Name, req.Amount, fee.Month, cfg["App:TuitionName"] ?? "Tuition");
                _ = Task.Run(async () =>
                {
                    // Fresh scope: the request's DbContext is gone after we return.
                    using var scope = app.Services.CreateScope();
                    await scope.ServiceProvider.GetRequiredService<MessageDispatcher>()
                        .SendDirect(s.ParentPhone, s.ParentName, text, s.Channel != Channel.Sms, s.Channel != Channel.WhatsApp);
                });
            }
            return Results.Ok(new { fee.Id, fee.Status, fee.PaidAmount });
        });

        auth.MapPost("/fees/{id:int}/pause", async (int id, PauseRequest req, AppDbContext db, Sync sync, ClaimsPrincipal u) =>
        {
            var fee = await db.FeeRecords.Include(f => f.Student).FirstOrDefaultAsync(f => f.Id == id);
            if (fee is null) return Results.NotFound();
            var today = Clock.TodayIst;

            if (req.Mode == "stop")
            {
                fee.Student!.RemindersOff = true;
                fee.Student.Version++;
            }
            else
            {
                var until = req.Mode == "date" && req.Until is { } d && d > today ? d : Clock.FirstOfNextMonth(today);
                // Pause every pending fee of this student, so older months don't keep reminding.
                var all = await db.FeeRecords.Where(f => f.StudentId == fee.StudentId && f.Status != FeeStatus.Paid).ToListAsync();
                foreach (var f in all)
                {
                    f.PausedUntil = until; f.PauseReason = req.Note; f.PausedBy = PausedBy.User; f.PausedByName = Who(u); f.Version++;
                }
            }
            await db.SaveChangesAsync();
            await sync.Changed("fees", Who(u), req.Mode == "stop" ? "Reminders stopped" : "Reminders paused", fee.Student!.Name);
            return Results.Ok();
        });

        auth.MapPost("/fees/{id:int}/resume", async (int id, AppDbContext db, Sync sync, ClaimsPrincipal u) =>
        {
            var fee = await db.FeeRecords.Include(f => f.Student).FirstOrDefaultAsync(f => f.Id == id);
            if (fee is null) return Results.NotFound();
            var all = await db.FeeRecords.Where(f => f.StudentId == fee.StudentId && f.Status != FeeStatus.Paid).ToListAsync();
            foreach (var f in all) { f.PausedUntil = null; f.PauseReason = null; f.PausedBy = null; f.PausedByName = null; f.Version++; }
            fee.Student!.RemindersOff = false;
            fee.Student.Version++;
            await db.SaveChangesAsync();
            await sync.Changed("fees", Who(u), "Reminders resumed", fee.Student.Name);
            return Results.Ok();
        });

        // ---------- Attendance ----------
        auth.MapGet("/attendance", async (int batchId, DateOnly date, AppDbContext db) =>
        {
            var students = await db.Students.Where(s => s.BatchId == batchId && s.IsActive).OrderBy(s => s.Name).ToListAsync();
            var ids = students.Select(s => s.Id).ToList();
            var marks = await db.Attendance.Where(a => a.Date == date && ids.Contains(a.StudentId)).ToDictionaryAsync(a => a.StudentId);
            var monthStart = new DateOnly(date.Year, date.Month, 1);
            var monthStats = await db.Attendance.Where(a => ids.Contains(a.StudentId) && a.Date >= monthStart && a.Date <= date)
                .GroupBy(a => a.StudentId)
                .Select(g => new { StudentId = g.Key, Present = g.Count(a => a.Present), Total = g.Count() })
                .ToDictionaryAsync(x => x.StudentId);
            return students.Select(s => new
            {
                s.Id, s.Name,
                present = marks.TryGetValue(s.Id, out var m) ? m.Present : (bool?)null,
                monthPresent = monthStats.TryGetValue(s.Id, out var st) ? st.Present : 0,
                monthTotal = monthStats.TryGetValue(s.Id, out var st2) ? st2.Total : 0
            });
        });

        auth.MapPost("/attendance", async (AttendanceRequest req, AppDbContext db, Sync sync, ClaimsPrincipal u) =>
        {
            var ids = req.Marks.Select(m => m.StudentId).ToList();
            var existing = await db.Attendance.Where(a => a.Date == req.Date && ids.Contains(a.StudentId)).ToDictionaryAsync(a => a.StudentId);
            foreach (var m in req.Marks)
            {
                if (existing.TryGetValue(m.StudentId, out var a)) { a.Present = m.Present; a.MarkedBy = Who(u); }
                else db.Attendance.Add(new Attendance { StudentId = m.StudentId, Date = req.Date, Present = m.Present, MarkedBy = Who(u) });
            }
            await db.SaveChangesAsync();
            await sync.Changed("attendance", Who(u), "Attendance saved", req.Date.ToString("yyyy-MM-dd"));
            return Results.Ok();
        });

        // ---------- Reminders ----------
        auth.MapGet("/reminders/today", async (AppDbContext db, IConfiguration cfg) =>
        {
            var startUtc = Clock.StartOfTodayUtc;
            var sent = await db.ReminderMessages.Where(m => m.CreatedAt >= startUtc && m.FeeRecordIds != "")
                .OrderBy(m => m.CreatedAt)
                .Select(m => new { m.Id, m.ParentName, m.ParentPhone, m.WantWhatsApp, m.WantSms, m.WhatsAppStatus, m.SmsStatus, m.Error, m.CreatedAt })
                .ToListAsync();
            return Results.Ok(new
            {
                dailyLimit = cfg.GetValue("Reminders:DailyLimit", 5),
                startHour = cfg.GetValue("Reminders:StartHour", 10),
                endHour = cfg.GetValue("Reminders:EndHour", 19),
                smsPhoneOnline = MessageDispatcher.SmsDeviceOnline,
                sent
            });
        });

        // ---------- Notifications ----------
        auth.MapGet("/notifications", async (AppDbContext db) =>
            await db.Notifications.OrderByDescending(n => n.CreatedAt).Take(50).ToListAsync());

        auth.MapPost("/notifications/{id:int}/read", async (int id, AppDbContext db) =>
        {
            var n = await db.Notifications.FindAsync(id);
            if (n is null) return Results.NotFound();
            n.Read = true;
            await db.SaveChangesAsync();
            return Results.NoContent();
        });

        // ---------- Settings ----------
        auth.MapGet("/settings/phrases", async (AppDbContext db) => await db.PausePhrases.OrderBy(p => p.Phrase).ToListAsync());

        admin.MapPost("/settings/phrases", async (PhraseRequest req, AppDbContext db, Sync sync, ClaimsPrincipal u) =>
        {
            var phrase = req.Phrase.Trim().ToLowerInvariant();
            if (phrase.Length < 2) return Results.BadRequest();
            if (!await db.PausePhrases.AnyAsync(p => p.Phrase == phrase)) db.PausePhrases.Add(new PausePhrase { Phrase = phrase });
            await db.SaveChangesAsync();
            await sync.Changed("settings", Who(u), "Pause phrase added", phrase);
            return Results.Ok();
        });

        admin.MapDelete("/settings/phrases/{id:int}", async (int id, AppDbContext db, Sync sync, ClaimsPrincipal u) =>
        {
            var p = await db.PausePhrases.FindAsync(id);
            if (p is null) return Results.NotFound();
            db.PausePhrases.Remove(p);
            await db.SaveChangesAsync();
            await sync.Changed("settings", Who(u), "Pause phrase removed", p.Phrase);
            return Results.NoContent();
        });

        admin.MapGet("/settings/channels", async (WhatsAppClient wa) =>
            Results.Ok(new { whatsapp = await wa.Status(), smsPhoneOnline = MessageDispatcher.SmsDeviceOnline }));

        // ---------- Webhook from wa-service (incoming WhatsApp replies) ----------
        api.MapPost("/webhooks/whatsapp", async (HttpRequest http, WhatsAppWebhook body, IConfiguration cfg, ReplyHandler replies) =>
        {
            if (http.Headers["X-Secret"] != cfg["WhatsApp:Secret"]) return Results.Unauthorized();
            await replies.HandleReply(body.From, body.Text, "WhatsApp");
            return Results.Ok();
        });

        app.MapGet("/health", () => Results.Ok(new { ok = true }));
    }

    private static StudentDto ToDto(Student s) => new(s.Id, s.Name, s.ClassName, s.Subject, s.BatchId, s.ParentName, s.ParentPhone,
        s.MonthlyFee, s.JoinedOn, s.IsActive, s.Channel, s.MessageLanguage, s.RemindersOff, s.Version);

    private static void Apply(Student s, StudentDto d)
    {
        s.Name = d.Name.Trim(); s.ClassName = d.ClassName.Trim(); s.Subject = d.Subject.Trim(); s.BatchId = d.BatchId;
        s.ParentName = d.ParentName.Trim(); s.ParentPhone = Clock.NormalizePhone(d.ParentPhone); s.MonthlyFee = d.MonthlyFee;
        s.JoinedOn = d.JoinedOn == default ? Clock.TodayIst : d.JoinedOn; s.IsActive = d.IsActive;
        s.Channel = d.Channel; s.MessageLanguage = d.MessageLanguage == "en" ? "en" : "hi"; s.RemindersOff = d.RemindersOff;
    }

    private static string MakeToken(User user, IConfiguration cfg)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(cfg["Jwt:Key"]!));
        var token = new JwtSecurityToken(
            claims:
            [
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new Claim(ClaimTypes.Name, user.Name),
                new Claim(ClaimTypes.Role, user.Role.ToString())
            ],
            expires: DateTime.UtcNow.AddDays(180), // family app: stay logged in
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
