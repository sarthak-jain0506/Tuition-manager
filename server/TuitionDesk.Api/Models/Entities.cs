namespace TuitionDesk.Api.Models;

public enum UserRole { Admin, Member }
public enum Channel { Both, WhatsApp, Sms }
public enum FeeStatus { Pending, Partial, Paid }
public enum PayMode { Cash, Upi, Other }
public enum PausedBy { Auto, User }
public enum MessageStatus { Queued, Sent, Failed }
public enum NotificationKind { AutoPaused, UnmatchedReply, SendFailed, Info }

public class User
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Phone { get; set; } = "";          // login id, 10 digits
    public string PasswordHash { get; set; } = "";
    public UserRole Role { get; set; } = UserRole.Member;
    public string Language { get; set; } = "hi";     // UI language: hi | en
}

public class Batch
{
    public int Id { get; set; }
    public string Name { get; set; } = "";           // e.g. "Class 8 · Science"
    public TimeOnly StartTime { get; set; }
    public bool IsActive { get; set; } = true;
    public int Version { get; set; }
}

public class Student
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string ClassName { get; set; } = "";
    public string Subject { get; set; } = "";
    public int? BatchId { get; set; }
    public Batch? Batch { get; set; }
    public string ParentName { get; set; } = "";
    public string ParentPhone { get; set; } = "";    // 10 digits, India
    public decimal MonthlyFee { get; set; }
    public DateOnly JoinedOn { get; set; }
    public bool IsActive { get; set; } = true;

    public Channel Channel { get; set; } = Channel.Both;
    public string MessageLanguage { get; set; } = "hi";
    public bool RemindersOff { get; set; }           // permanent stop for this student

    public int Version { get; set; }
}

public class FeeRecord
{
    public int Id { get; set; }
    public int StudentId { get; set; }
    public Student? Student { get; set; }
    public int Year { get; set; }
    public int Month { get; set; }
    public decimal Amount { get; set; }
    public decimal PaidAmount { get; set; }
    public FeeStatus Status { get; set; } = FeeStatus.Pending;

    public DateOnly? PausedUntil { get; set; }
    public string? PauseReason { get; set; }         // parent's reply text or a note
    public PausedBy? PausedBy { get; set; }
    public string? PausedByName { get; set; }

    public int RemindersSent { get; set; }
    public DateTime? LastReminderAt { get; set; }
    public int Version { get; set; }

    public List<Payment> Payments { get; set; } = new();
}

// Append-only: payments are never edited, only added (or reversed with a negative entry).
public class Payment
{
    public int Id { get; set; }
    public int FeeRecordId { get; set; }
    public FeeRecord? FeeRecord { get; set; }
    public decimal Amount { get; set; }
    public PayMode Mode { get; set; }
    public DateOnly PaidOn { get; set; }
    public string RecordedBy { get; set; } = "";
    public DateTime RecordedAt { get; set; }
    public Guid ClientId { get; set; }               // idempotency key from the offline queue
}

public class Attendance
{
    public int Id { get; set; }
    public int StudentId { get; set; }
    public DateOnly Date { get; set; }
    public bool Present { get; set; }
    public string MarkedBy { get; set; } = "";
}

public class ReminderMessage
{
    public int Id { get; set; }
    public string ParentPhone { get; set; } = "";
    public string ParentName { get; set; } = "";
    public string Text { get; set; } = "";
    public string FeeRecordIds { get; set; } = "";   // comma separated
    public MessageStatus WhatsAppStatus { get; set; } = MessageStatus.Queued;
    public MessageStatus SmsStatus { get; set; } = MessageStatus.Queued;
    public bool WantWhatsApp { get; set; }
    public bool WantSms { get; set; }
    public string? Error { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? SentAt { get; set; }
}

public class PausePhrase
{
    public int Id { get; set; }
    public string Phrase { get; set; } = "";
}

public class Notification
{
    public int Id { get; set; }
    public NotificationKind Kind { get; set; }
    public string Title { get; set; } = "";
    public string Body { get; set; } = "";
    public int? FeeRecordId { get; set; }
    public bool Read { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class AuditLog
{
    public long Id { get; set; }
    public string Who { get; set; } = "";
    public string Action { get; set; } = "";
    public string Detail { get; set; } = "";
    public DateTime At { get; set; }
}

public class AppSetting
{
    public string Key { get; set; } = "";
    public string Value { get; set; } = "";
}
