using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MySqlConnector;
using TuitionCenter.DAL.Entities;

namespace TuitionCenter.DAL.Data;

/// <summary>Startup tasks for the database: apply migrations and, in Development, add demo data.</summary>
public static class DatabaseSetup
{
    /// <summary>Applies any pending migrations, then seeds demo data when <paramref name="seedDemoData"/> is true.</summary>
    public static async Task MigrateAndSeedAsync(IServiceProvider services, bool seedDemoData)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TuitionDbContext>();
        await db.Database.MigrateAsync();
        if (!seedDemoData) return;

        await SeedCentreAsync(db);
        await SeedStudentsAsync(db);
        await SeedMissingTeachersAsync(db);
    }

    /// <summary>
    /// Prints every table in the configured database with its columns, column types and
    /// whether they allow NULL (run the API with --inspect-db).
    /// </summary>
    public static async Task PrintTablesAsync(string connectionString)
    {
        await using var connection = new MySqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new MySqlCommand(
            "SELECT TABLE_NAME, COLUMN_NAME, COLUMN_TYPE, IS_NULLABLE FROM information_schema.columns " +
            "WHERE table_schema = DATABASE() ORDER BY TABLE_NAME, ORDINAL_POSITION", connection);
        await using var reader = await command.ExecuteReaderAsync();
        string? currentTable = null;
        while (await reader.ReadAsync())
        {
            var table = reader.GetString(0);
            if (table != currentTable) { Console.WriteLine(table); currentTable = table; }
            Console.WriteLine($"    {reader.GetString(1)} {reader.GetString(2)}{(reader.GetString(3) == "YES" ? " NULL" : "")}");
        }
        await reader.CloseAsync();

        // Stored procedures already in the database.
        await using var routines = new MySqlCommand(
            "SELECT ROUTINE_NAME FROM information_schema.routines WHERE routine_schema = DATABASE() AND routine_type = 'PROCEDURE' ORDER BY ROUTINE_NAME",
            connection);
        await using var routineReader = await routines.ExecuteReaderAsync();
        Console.WriteLine("stored procedures:");
        while (await routineReader.ReadAsync()) Console.WriteLine($"    {routineReader.GetString(0)}");
    }

    // Empty database: classes Nursery-Class 10, subjects, one admin, three teachers and a welcome notice.
    private static async Task SeedCentreAsync(TuitionDbContext db)
    {
        if (await db.Users.AnyAsync()) return;

        var classes = new[]
        {
            "Nursery", "LKG", "UKG", "Class 1", "Class 2", "Class 3", "Class 4", "Class 5", "Class 6", "Class 7", "Class 8", "Class 9",
            "Class 10"
        }
            .Select((name, index) => new ClassRoom
            {
                Name = name,
                Section = "A",
                AcademicYear = "2026-27",
                Capacity = index < 3 ? 20 : 30,
            }).ToArray();
        db.Classes.AddRange(classes);
        db.Subjects.AddRange(new[]
        {
            "English", "Telugu", "Hindi", "Mathematics", "Science", "Physics", "Chemistry", "Biology", "Social Studies", "Computer Science"
        }
            .Select(name => new Subject { Name = name }));

        var admin = new AppUser
        {
            Email = "admin@brightpath.local",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("BrightPath!2026"),
            FirstName = "Aarav",
            LastName = "Shah",
            Role = "Admin",
        };
        var teachers = new[]
        {
            new AppUser
            {
                Email = "teacher@brightpath.local",
                PasswordHash = BCrypt.Net.BCrypt.HashPassword("TeachBright!26"),
                FirstName = "Maya",
                LastName = "Rao",
                Role = "Teacher",
            },
            new AppUser
            {
                Email = "teacher2@brightpath.local",
                PasswordHash = BCrypt.Net.BCrypt.HashPassword("TeachBright!26"),
                FirstName = "Dev",
                LastName = "Patel",
                Role = "Teacher",
            },
            new AppUser
            {
                Email = "teacher3@brightpath.local",
                PasswordHash = BCrypt.Net.BCrypt.HashPassword("TeachBright!26"),
                FirstName = "Leela",
                LastName = "Menon",
                Role = "Teacher",
            }
        };
        db.Users.Add(admin);
        db.Users.AddRange(teachers);
        await db.SaveChangesAsync();

        // First teacher looks after the first six classes, the others share the rest (class-level assignments).
        db.TeacherAssignments.AddRange(teachers.SelectMany((teacher, index) =>
            (index == 0 ? classes.Take(6) : classes.Skip(6)).Select(classRoom => new TeacherAssignment
            {
                TeacherUserId = teacher.Id,
                ClassRoomId = classRoom.Id,
            })));
        await db.SaveChangesAsync();

        db.Announcements.Add(new Announcement
        {
            Title = "Welcome to BrightPath",
            Message = "A new term of learning begins. We are glad you are here.",
            CreatedByUserId = admin.Id,
        });
        await db.SaveChangesAsync();
    }

    // Fifteen demo students (student01..student15@brightpath.local, admission numbers STD2026001..015).
    private static async Task SeedStudentsAsync(TuitionDbContext db)
    {
        var classrooms = await db.Classes.Where(c => c.IsActive).OrderBy(c => c.Id).ToArrayAsync();
        if (classrooms.Length == 0) return;

        var firstNames = new[]
        {
            "Aanya", "Vihaan", "Ira", "Advait", "Anaya", "Arjun", "Diya", "Kabir", "Meera", "Reyansh", "Sara", "Vivaan", "Myra", "Aarav",
            "Tara"
        };
        var lastNames = new[]
        {
            "Shah", "Rao", "Patel", "Khan", "Das", "Iyer", "Nair", "Gupta", "Reddy", "Mehta", "Joshi", "Singh", "Kapoor", "Verma", "Menon"
        };
        for (var i = 1; i <= firstNames.Length; i++)
        {
            var email = $"student{i:00}@brightpath.local";
            var admissionNumber = $"STD2026{i:000}";
            if (await db.Users.AnyAsync(u => u.Email == email) || await db.Students.AnyAsync(s => s.AdmissionNumber == admissionNumber))
                continue;
            var user = new AppUser
            {
                Email = email,
                PasswordHash = BCrypt.Net.BCrypt.HashPassword("StudentBright!26"),
                FirstName = firstNames[i - 1],
                LastName = lastNames[i - 1],
                Role = "Student",
            };
            db.Students.Add(new Student
            {
                AdmissionNumber = admissionNumber,
                User = user,
                ClassRoomId = classrooms[(i - 1) % classrooms.Length].Id,
                ParentName = $"Parent {i:00}",
                ParentPhone = $"900000{i:0000}",
                Status = "Active"
            });
        }
        if (db.ChangeTracker.HasChanges()) await db.SaveChangesAsync();
    }

    // Older databases may have fewer than three teachers; top them up.
    private static async Task SeedMissingTeachersAsync(TuitionDbContext db)
    {
        var teacherCount = await db.Users.CountAsync(u => u.Role == "Teacher");
        var classrooms = await db.Classes.Where(c => c.IsActive).OrderBy(c => c.Id).ToArrayAsync();
        while (teacherCount < 3 && classrooms.Length > 0)
        {
            teacherCount++;
            var teacher = new AppUser
            {
                Email = $"teacher{teacherCount}@brightpath.local",
                PasswordHash = BCrypt.Net.BCrypt.HashPassword("TeachBright!26"),
                FirstName = teacherCount == 3 ? "Leela" : $"Teacher{teacherCount}",
                LastName = "Menon",
                Role = "Teacher"
            };
            db.Users.Add(teacher);
            await db.SaveChangesAsync();
            db.TeacherAssignments.AddRange(classrooms.Where((_, index) => index % teacherCount == 0)
                .Select(c => new TeacherAssignment { TeacherUserId = teacher.Id, ClassRoomId = c.Id }));
            await db.SaveChangesAsync();
        }
    }
}
