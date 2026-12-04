# Beneflex Connect

C# Windows Forms (.NET 10) application for **Beneflex Architects**. It is built on the same base as the
Hotel Reservations Manager (Theme.cs, PagedGrid, EditDialog, login window, dashboard built in code), but it
solves the six problems the Beneflex staff describe in the case study.

---

## 1. Analysis – what the company has now and what does not work

| # | Who | Problem today (what doesn't work) | What the app must have |
|---|-----|-----------------------------------|------------------------|
| A | Sales manager | Does not know where the sales team are, so a new enquiry waits. | **Team locator**: live status, location and city of every architect. **Enquiries** with a **"Send architect"** button that suggests the best free architect in the same city, books the visit and notifies him at once. |
| B | Sales support administrator | Cannot see everyone's appointments together and interrupts customer meetings with calls. | **Shared calendar**: every person in one column on the same screen, a red "now" line, and a **"Call: Yes / After 11:30"** label for each person. A warning appears before calling someone who is with a customer. |
| C | General manager | Anyone can read the information on the sales people's tablets. | **Security**: PBKDF2 password hashes, strong password rules, account lock after 5 wrong passwords, **auto-lock after 5 minutes idle**, a **Lock** button, **AES-256 encrypted data file** with a DPAPI-protected key, role-based access (architects see only their own customers and projects) and an **audit log**. |
| D | Marketing manager | Customers want to see plans and images in more detail, plus video. | **Zoomable full-screen viewer** (wheel or buttons, drag to move, F11) and a **customer presentation in the browser** (HTML page with large images and an HTML5 `<video>` player, which works on any device). |
| E | Sales representative | Too many emails, so less time for customers. | **Team chat**: channels (General, Sales, Announcements) and direct messages. Automatic notifications (new enquiry, calendar changes, uploads) come here instead of email, with unread badges and a sound. |
| F | Sales representative | Photos from cameras have to be moved between programs and devices. | **Central media library per project**: upload, import a whole camera card or phone folder (DCIM), drag & drop, thumbnails, kinds (photo, plan, render, video, document) and duplicate checks. It is stored in **one shared folder** (OneDrive, SharePoint or NAS) that every device can see. |

---

## 2. App structure

```
LoginForm ──► MainDashboard
               ├── header:  My status | Settings (admin) | Lock | Log out
               ├── stat cards: Architects free now · New enquiries · Appointments today · Unread messages
               └── sidebar sections (depend on the role):
                    Team locator   (A, B)  TeamView, MyStatusForm, QuickMessageForm
                    Enquiries      (A)     EnquiriesView, EnquiryEditForm, AssignEnquiryForm
                    Calendar       (B)     CalendarView, ScheduleBoard, AppointmentEditForm
                    Projects       (D, F)  ProjectsView, ProjectEditForm, MediaGalleryForm, MediaViewerForm, MediaEditForm
                    Customers              ClientsView, ClientEditForm
                    Team chat      (E)     MessagesView
                    Employees      (C)     UsersView, UserEditForm       – administrator only
                    Audit log      (C)     AuditView, SettingsForm       – administrator / general manager
```

| File | What it does |
|------|--------------|
| Models.cs | User, Role, WorkStatus, Client, Enquiry, Appointment, Project, MediaFile, ChatMessage, AuditEntry, AppData, AppSettings, ComboItem |
| Database.cs | Encrypted save/load, settings, audit log, calendar helpers (`CanCallNow`, `FreeFrom`, `FindClash`), `SuggestArchitects`, messages |
| Security.cs | `PasswordHasher` (PBKDF2), `SecureStore` (AES-256-GCM; random key protected by Windows DPAPI), `IdleWatcher` (auto-lock) |
| MediaStorage.cs | Shared project folders, import, thumbnails, browser presentation (HTML + video) |
| DemoData.cs | Demo users, customers, projects, appointments, enquiries, messages and demo pictures drawn in code |
| Theme.cs / PagedGrid.cs / EditDialog.cs / Validation.cs | Reused from the hotel project (new colors, several header buttons, stronger passwords) |

### Roles

| Role | Can do |
|------|--------|
| Administrator (IT) | Everything + employees, settings, audit log, unlock accounts |
| General manager | Everything + audit log |
| Sales manager / Sales support | All enquiries, assign architects, book appointments for anyone |
| Sales architect | Own status, own calendar, own enquiries, own projects and customers, chat |

---

## 3. How to run

1. Open `BeneflexConnect.slnx` (or `.csproj`) in Visual Studio 2022/2026 with .NET 10.
2. Press **F5**. On the first start the app creates the following next to the .exe:
   - `beneflex_data.dat` – the **encrypted** database
   - `beneflex.key` – the encryption key, protected by your Windows account
   - `settings.json` – the media folder path and security options
   - `BeneflexStorage\Project_0001 …` – the project photos, plans and videos
3. To reset everything, delete those files and folders.

### Demo accounts

The usernames and passwords are in the separate file **Demo_Accounts.md**. They are no longer shown on the login screen.

| former | former123 | Inactive – login denied |

### Things to try in the demo
1. Log in as **sales**, go to **Enquiries**, select *Nadia Ruseva* and click **Send architect**. Boris (free, in Varna) is normally suggested first. Click **Send now**.
2. Log in as **boris** and open **Team chat**. The notification with the customer's details is already there.
3. Log in as **support** and open **Calendar**. Every column header shows whether you can call that person. Anna is marked red because she is with a customer, and anyone in a meeting shows **"Call: After hh:mm"**.
4. Open **Projects**, then **Photos, plans & video**. Click the floor plan and zoom with the mouse wheel. Then click **Customer presentation** to open it in the browser.
5. Type a wrong password 5 times. The account is locked and the attempt appears in the **Audit log** (admin).

---

## 4. Conclusion – how much it helps
- An enquiry gets an architect in **seconds** instead of several phone calls (A).
- One screen shows the whole team's day, so there are **no calls during customer meetings** (B).
- A lost tablet no longer exposes customer data: the file is **encrypted**, the app **locks itself** and every access is **logged** (C).
- Customers see **large, zoomable plans and videos in any browser** (D).
- Internal emails are replaced by a **team chat with automatic notifications** (E).
- Photos are uploaded **once** to a shared folder and are available on **every device** (F).
