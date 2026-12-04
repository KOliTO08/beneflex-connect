using System;
using System.Collections.Generic;

namespace BeneflexConnect
{
    // ===================== EMPLOYEES =====================
    public enum Role
    {
        Administrator,      // IT person: everything + employees + settings + audit log
        GeneralManager,     // sees everything + audit log
        SalesManager,       // receives enquiries and sends architects to customers
        SalesSupport,       // books appointments, knows when to call people
        SalesArchitect      // sales representative = qualified architect
    }

    /// <summary>Where an architect is / what he is doing right now (problem A).</summary>
    public enum WorkStatus
    {
        Available,
        InOffice,
        OnSiteVisit,
        WithCustomer,
        Travelling,
        OffDuty
    }

    public class User
    {
        public int Id { get; set; }
        public string Username { get; set; } = string.Empty;
        public string PasswordHash { get; set; } = string.Empty;   // PBKDF2, never plain text
        public string FirstName { get; set; } = string.Empty;
        public string LastName { get; set; } = string.Empty;
        public string Phone { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public Role Role { get; set; } = Role.SalesArchitect;
        public bool IsActive { get; set; } = true;

        // ---- security (problem C) ----
        public int FailedLogins { get; set; }
        public DateTime? LockedUntil { get; set; }

        // ---- team locator (problem A) ----
        public WorkStatus Status { get; set; } = WorkStatus.InOffice;
        public string Location { get; set; } = "Office";           // e.g. "Site: 12 Rose St."
        public string City { get; set; } = string.Empty;           // used to find the nearest architect
        public DateTime StatusUpdatedAt { get; set; } = DateTime.Now;

        public string FullName => $"{FirstName} {LastName}".Trim();
        public bool IsSales => Role == Role.SalesArchitect || Role == Role.SalesManager;
        public bool IsLocked => LockedUntil != null && LockedUntil.Value > DateTime.Now;
        public bool CanManage => Role is Role.Administrator or Role.GeneralManager or Role.SalesManager or Role.SalesSupport;
        public bool CanSeeAudit => Role is Role.Administrator or Role.GeneralManager;
    }

    // ===================== CUSTOMERS =====================
    public class Client
    {
        public int Id { get; set; }
        public string FirstName { get; set; } = string.Empty;
        public string LastName { get; set; } = string.Empty;
        public string Phone { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string City { get; set; } = string.Empty;
        public string Address { get; set; } = string.Empty;

        public string FullName => $"{FirstName} {LastName}";
    }

    // ===================== ENQUIRIES (problem A) =====================
    public enum EnquiryStatus { New, Assigned, Visited, Closed }

    public class Enquiry
    {
        public int Id { get; set; }
        public DateTime ReceivedAt { get; set; } = DateTime.Now;
        public string CustomerName { get; set; } = string.Empty;
        public string Phone { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string City { get; set; } = string.Empty;
        public string Address { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public EnquiryStatus Status { get; set; } = EnquiryStatus.New;
        public int? AssignedUserId { get; set; }
        public DateTime? AssignedAt { get; set; }
    }

    // ===================== SHARED CALENDAR (problem B) =====================
    public enum AppointmentType { CustomerMeeting, SiteVisit, InternalMeeting, Travel, Other }

    public class Appointment
    {
        public int Id { get; set; }
        public int UserId { get; set; }                  // whose calendar
        public int? ProjectId { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Location { get; set; } = string.Empty;
        public AppointmentType Type { get; set; } = AppointmentType.CustomerMeeting;
        public DateTime Start { get; set; }
        public DateTime End { get; set; }
        public int CreatedByUserId { get; set; }

        /// <summary>Meetings with customers / on site must NOT be interrupted by phone calls.</summary>
        public bool DoNotDisturb => Type is AppointmentType.CustomerMeeting or AppointmentType.SiteVisit or AppointmentType.InternalMeeting;
    }

    // ===================== PROJECTS + MEDIA (problems D and F) =====================
    public enum ProjectStage { FirstVisit, Concept, Design, Approval, Construction, Finished }

    public class Project
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public int ClientId { get; set; }
        public int ArchitectId { get; set; }
        public string City { get; set; } = string.Empty;
        public string Address { get; set; } = string.Empty;
        public ProjectStage Stage { get; set; } = ProjectStage.FirstVisit;
        public DateTime CreatedAt { get; set; } = DateTime.Today;
    }

    public enum MediaKind { Photo, Plan, Render, Video, Document }

    public class MediaFile
    {
        public int Id { get; set; }
        public int ProjectId { get; set; }
        public string StoredName { get; set; } = string.Empty;    // file name inside the project folder
        public string OriginalName { get; set; } = string.Empty;
        public MediaKind Kind { get; set; }
        public string Description { get; set; } = string.Empty;
        public long SizeBytes { get; set; }
        public int UploadedByUserId { get; set; }
        public DateTime UploadedAt { get; set; } = DateTime.Now;
        public bool VisibleToClient { get; set; } = true;          // included in the customer presentation
    }

    // ===================== TEAM MESSAGES instead of e-mail (problem E) =====================
    public class ChatMessage
    {
        public int Id { get; set; }
        public int FromUserId { get; set; }
        /// <summary>Direct message to one person (null = message in a channel).</summary>
        public int? ToUserId { get; set; }
        /// <summary>Channel name, e.g. "General", "Sales" or "Project #3". Empty for direct messages.</summary>
        public string Channel { get; set; } = string.Empty;
        public string Text { get; set; } = string.Empty;
        public DateTime SentAt { get; set; } = DateTime.Now;
        public bool IsSystem { get; set; }                         // automatic notification
        public List<int> ReadByUserIds { get; set; } = new List<int>();
    }

    // ===================== AUDIT LOG (problem C) =====================
    public class AuditEntry
    {
        public int Id { get; set; }
        public DateTime Time { get; set; } = DateTime.Now;
        public string Username { get; set; } = string.Empty;
        public string Action { get; set; } = string.Empty;
    }

    /// <summary>Everything that is written (encrypted) to the data file.</summary>
    public class AppData
    {
        public List<User> Users { get; set; } = new List<User>();
        public List<Client> Clients { get; set; } = new List<Client>();
        public List<Enquiry> Enquiries { get; set; } = new List<Enquiry>();
        public List<Appointment> Appointments { get; set; } = new List<Appointment>();
        public List<Project> Projects { get; set; } = new List<Project>();
        public List<MediaFile> Media { get; set; } = new List<MediaFile>();
        public List<ChatMessage> Messages { get; set; } = new List<ChatMessage>();
        public List<AuditEntry> Audit { get; set; } = new List<AuditEntry>();
    }

    /// <summary>Non-secret settings (settings.json). Changed by the administrator.</summary>
    public class AppSettings
    {
        /// <summary>Shared media folder. Point it to a OneDrive / SharePoint / NAS folder so every device sees the same photos.</summary>
        public string StoragePath { get; set; } = string.Empty;
        public int IdleLockMinutes { get; set; } = 5;
        public int MaxFailedLogins { get; set; } = 5;
        public int LockoutMinutes { get; set; } = 15;
    }

    /// <summary>Item for ComboBox / ListBox: shows Text, keeps the object in Value.</summary>
    public class ComboItem<T>
    {
        public string Text { get; }
        public T Value { get; }
        public ComboItem(string text, T value) { Text = text; Value = value; }
        public override string ToString() => Text;
    }
}
