using GreaseMonkeyJournal.Api.Components.DbContext;
using GreaseMonkeyJournal.Api.Components.Models;
using GreaseMonkeyJournal.Api.Components.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging;
using Moq;

namespace GreaseMonkeyJournal.Tests.Services;

public class ReminderServiceTests
{
    private VehicleLogDbContext GetDbContext()
    {
        var options = new DbContextOptionsBuilder<VehicleLogDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;
        
        var context = new VehicleLogDbContext(options);
        
        // Seed the database with test data
        context.Vehicles.Add(new Vehicle 
        { 
            Id = 1, 
            Make = "Toyota", 
            Model = "Corolla", 
            Year = 2020, 
            Registration = "ABC123",
            SpeedometerType = SpeedometerType.KM
        });
        
        context.Reminders.AddRange(
            new Reminder
            { 
                Id = 1, 
                VehicleId = 1, 
                Description = "Oil Change", 
                DueDate = DateTime.UtcNow.AddDays(30),
                Type = "Maintenance",
                IsCompleted = false,
                DueSpeedometerReading = 20000
            },
            new Reminder
            { 
                Id = 2, 
                VehicleId = 1, 
                Description = "Tire Rotation", 
                DueDate = DateTime.UtcNow.AddDays(60),
                Type = "Maintenance",
                IsCompleted = false,
                DueSpeedometerReading = 25000
            }
        );
        
        context.SaveChanges();
        
        return context;
    }
    
    [Fact]
    public async Task GetRemindersForVehicleAsync_ReturnsCorrectReminders()
    {
        // Arrange
        using var context = GetDbContext();
        var mockLogEntryService = new Mock<ILogEntryService>();
        var mockLogger = new Mock<ILogger<ReminderService>>();
        IReminderService service = new ReminderService(context, mockLogEntryService.Object, mockLogger.Object);
        
        // Act
        var result = await service.GetRemindersForVehicleAsync(1);
        
        // Assert
        Assert.Equal(2, result.Count);
        Assert.Contains(result, r => r.Description == "Oil Change");
        Assert.Contains(result, r => r.Description == "Tire Rotation");
    }
    
    [Fact]
    public async Task GetReminderByIdAsync_ReturnsCorrectReminder()
    {
        // Arrange
        using var context = GetDbContext();
        var mockLogEntryService = new Mock<ILogEntryService>();
        var mockLogger = new Mock<ILogger<ReminderService>>();
        IReminderService service = new ReminderService(context, mockLogEntryService.Object, mockLogger.Object);
        
        // Act
        var result = await service.GetReminderByIdAsync(1);
        
        // Assert
        Assert.NotNull(result);
        Assert.Equal("Oil Change", result.Description);
        Assert.Equal(1, result.VehicleId);
    }
    
    [Fact]
    public async Task GetReminderByIdAsync_WithInvalidId_ReturnsNull()
    {
        // Arrange
        using var context = GetDbContext();
        var mockLogEntryService = new Mock<ILogEntryService>();
        var mockLogger = new Mock<ILogger<ReminderService>>();
        IReminderService service = new ReminderService(context, mockLogEntryService.Object, mockLogger.Object);
        
        // Act
        var result = await service.GetReminderByIdAsync(999);
        
        // Assert
        Assert.Null(result);
    }
    
    [Fact]
    public async Task AddReminderAsync_AddsReminderToDatabase()
    {
        // Arrange
        using var context = GetDbContext();
        var mockLogEntryService = new Mock<ILogEntryService>();
        var mockLogger = new Mock<ILogger<ReminderService>>();
        IReminderService service = new ReminderService(context, mockLogEntryService.Object, mockLogger.Object);
        var newReminder = new Reminder
        {
            VehicleId = 1,
            Description = "Brake Inspection",
            Type = "Maintenance",
            DueDate = DateTime.UtcNow.AddDays(90),
            IsCompleted = false
        };
        
        // Act
        await service.AddReminderAsync(newReminder);
        
        // Assert
        var reminder = await context.Reminders.FirstOrDefaultAsync(r => r.Description == "Brake Inspection");
        Assert.NotNull(reminder);
        Assert.Equal(1, reminder.VehicleId);
        Assert.Equal("Maintenance", reminder.Type);
    }
    
    [Fact]
    public async Task UpdateReminderAsync_UpdatesExistingReminder()
    {
        // Arrange
        using var context = GetDbContext();
        var mockLogEntryService = new Mock<ILogEntryService>();
        var mockLogger = new Mock<ILogger<ReminderService>>();
        IReminderService service = new ReminderService(context, mockLogEntryService.Object, mockLogger.Object);
        var reminder = await context.Reminders.FindAsync(1);
        Assert.NotNull(reminder);
        
        // Modify the reminder
        reminder.Description = "Oil Change - Updated";
        reminder.Type = "Repair";
        
        // Act
        await service.UpdateReminderAsync(reminder);
        
        // Assert
        var updatedReminder = await context.Reminders.FindAsync(1);
        Assert.NotNull(updatedReminder);
        Assert.Equal("Oil Change - Updated", updatedReminder.Description);
        Assert.Equal("Repair", updatedReminder.Type);
    }

    [Fact]
    public async Task UpdateReminderAsync_WithDetachedCopy_UpdatesEditableFieldsOnly()
    {
        // Arrange
        using var context = GetDbContext();
        var mockLogEntryService = new Mock<ILogEntryService>();
        var mockLogger = new Mock<ILogger<ReminderService>>();
        IReminderService service = new ReminderService(context, mockLogEntryService.Object, mockLogger.Object);
        var tracked = await context.Reminders.FindAsync(1);
        Assert.NotNull(tracked);
        var newDueDate = new DateTime(2030, 5, 1);
        var copy = new Reminder
        {
            Id = 1,
            VehicleId = 99,
            IsCompleted = true,
            Description = "Oil Change - Edited",
            Type = "repair",
            DueDate = newDueDate,
            DueSpeedometerReading = 21000.5m
        };

        // Act
        await service.UpdateReminderAsync(copy);

        // Assert
        var updatedReminder = await context.Reminders.FindAsync(1);
        Assert.NotNull(updatedReminder);
        Assert.Equal("Oil Change - Edited", updatedReminder.Description);
        Assert.Equal("repair", updatedReminder.Type);
        Assert.Equal(newDueDate, updatedReminder.DueDate);
        Assert.Equal(21000.5m, updatedReminder.DueSpeedometerReading);
        Assert.Equal(1, updatedReminder.VehicleId);
        Assert.False(updatedReminder.IsCompleted);
    }

    [Fact]
    public async Task UpdateReminderAsync_NonExistentId_ThrowsInvalidOperationException()
    {
        // Arrange
        using var context = GetDbContext();
        var mockLogEntryService = new Mock<ILogEntryService>();
        var mockLogger = new Mock<ILogger<ReminderService>>();
        IReminderService service = new ReminderService(context, mockLogEntryService.Object, mockLogger.Object);
        var reminder = new Reminder { Id = 999, VehicleId = 1, Description = "Missing", Type = "repair", DueDate = DateTime.Today };

        // Act & Assert
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.UpdateReminderAsync(reminder));
    }
    
    [Fact]
    public async Task DeleteReminderAsync_RemovesReminderFromDatabase()
    {
        // Arrange
        using var context = GetDbContext();
        var mockLogEntryService = new Mock<ILogEntryService>();
        var mockLogger = new Mock<ILogger<ReminderService>>();
        IReminderService service = new ReminderService(context, mockLogEntryService.Object, mockLogger.Object);
        
        // Verify reminder exists before delete
        var reminder = await context.Reminders.FindAsync(1);
        Assert.NotNull(reminder);
        
        // Act
        await service.DeleteReminderAsync(1);
        
        // Assert
        reminder = await context.Reminders.FindAsync(1);
        Assert.Null(reminder);
    }
    
    [Fact]
    public async Task CompleteReminderAsync_MarksReminderCompletedAndCreatesLogEntry()
    {
        // Arrange
        using var context = GetDbContext();
        var mockLogEntryService = new Mock<ILogEntryService>();
        mockLogEntryService
            .Setup(x => x.AddAsync(It.IsAny<LogEntry>()))
            .Returns(Task.CompletedTask)
            .Verifiable();
        var mockLogger = new Mock<ILogger<ReminderService>>();
        
        IReminderService service = new ReminderService(context, mockLogEntryService.Object, mockLogger.Object);
        
        // Act
        await service.CompleteReminderAsync(1, new ReminderCompletion
        {
            LogDescription = "Completed oil change",
            LogDate = DateTime.Today
        });
        
        // Assert
        var reminder = await context.Reminders.FindAsync(1);
        Assert.NotNull(reminder);
        Assert.True(reminder.IsCompleted);
        
        // Verify log entry service was called
        mockLogEntryService.Verify(x => x.AddAsync(It.Is<LogEntry>(le => 
            le.VehicleId == 1 && 
            le.Description == "Completed oil change" && 
            le.Date == DateTime.Today)), Times.Once);
    }
    
    [Fact]
    public async Task CompleteReminderAsync_WithRecreate_CreatesNewReminder()
    {
        // Arrange
        using var context = GetDbContext();
        var mockLogEntryService = new Mock<ILogEntryService>();
        mockLogEntryService
            .Setup(x => x.AddAsync(It.IsAny<LogEntry>()))
            .Returns(Task.CompletedTask);
        var mockLogger = new Mock<ILogger<ReminderService>>();
        
        IReminderService service = new ReminderService(context, mockLogEntryService.Object, mockLogger.Object);
        var newDueDate = DateTime.Today.AddDays(30);
        
        // Act
        await service.CompleteReminderAsync(1, new ReminderCompletion
        {
            LogDescription = "Completed oil change",
            LogDate = DateTime.Today,
            ScheduleNext = true,
            NextDueDate = newDueDate
        });
        
        // Assert
        var originalReminder = await context.Reminders.FindAsync(1);
        Assert.NotNull(originalReminder);
        Assert.True(originalReminder.IsCompleted);
        
        var newReminder = await context.Reminders
            .FirstOrDefaultAsync(r => r.Id != 1 && r.VehicleId == 1 && r.Description == "Oil Change" && !r.IsCompleted);
        Assert.NotNull(newReminder);
        Assert.Equal(newDueDate, newReminder.DueDate);
    }

    [Fact]
    public async Task GetAllRemindersWithVehicleAsync_ReturnsRemindersWithVehicleInfo()
    {
        // Arrange
        using var context = GetDbContext();
        var mockLogEntryService = new Mock<ILogEntryService>();
        var mockLogger = new Mock<ILogger<ReminderService>>();
        IReminderService service = new ReminderService(context, mockLogEntryService.Object, mockLogger.Object);
        
        // Act
        var result = await service.GetAllRemindersWithVehicleAsync();
        
        // Assert
        Assert.Equal(2, result.Count);
        Assert.All(result, r => Assert.NotNull(r.Vehicle));
        Assert.Contains(result, r => r.Vehicle != null && r.Vehicle.Make == "Toyota");
    }

    [Fact]
    public async Task GetAllRemindersWithVehicleAsync_ExcludesRemindersOfArchivedVehicles()
    {
        // Arrange
        using var context = GetDbContext();
        context.Vehicles.Add(new Vehicle { Id = 2, Make = "Honda", Model = "Civic", Year = 2019, Registration = "DEF456", IsArchived = true });
        context.Reminders.Add(new Reminder { Id = 3, VehicleId = 2, Description = "Sold car service", DueDate = DateTime.UtcNow.AddDays(10), Type = "Maintenance" });
        context.SaveChanges();
        var mockLogEntryService = new Mock<ILogEntryService>();
        var mockLogger = new Mock<ILogger<ReminderService>>();
        IReminderService service = new ReminderService(context, mockLogEntryService.Object, mockLogger.Object);

        // Act
        var result = await service.GetAllRemindersWithVehicleAsync();

        // Assert
        Assert.Equal(2, result.Count);
        Assert.DoesNotContain(result, r => r.VehicleId == 2);
    }

    [Fact]
    public async Task AddReminderAsync_WithNullReminder_ThrowsArgumentNullException()
    {
        // Arrange
        using var context = GetDbContext();
        var mockLogEntryService = new Mock<ILogEntryService>();
        var mockLogger = new Mock<ILogger<ReminderService>>();
        IReminderService service = new ReminderService(context, mockLogEntryService.Object, mockLogger.Object);

        // Act & Assert
        await Assert.ThrowsAsync<ArgumentNullException>(() => service.AddReminderAsync(null!));
    }

    [Fact]
    public async Task CompleteReminderAsync_WithEmptyDescription_ThrowsArgumentException()
    {
        // Arrange
        using var context = GetDbContext();
        var mockLogEntryService = new Mock<ILogEntryService>();
        var mockLogger = new Mock<ILogger<ReminderService>>();
        IReminderService service = new ReminderService(context, mockLogEntryService.Object, mockLogger.Object);

        // Act & Assert
        await Assert.ThrowsAsync<ArgumentException>(() => 
            service.CompleteReminderAsync(1, new ReminderCompletion { LogDescription = "", LogDate = DateTime.Today }));
    }

    [Fact]
    public async Task CompleteReminderAsync_SavesLogEntryFields()
    {
        // Arrange
        using var context = GetDbContext();
        var mockLogEntryService = new Mock<ILogEntryService>();
        LogEntry? savedEntry = null;
        mockLogEntryService
            .Setup(x => x.AddAsync(It.IsAny<LogEntry>()))
            .Callback<LogEntry>(le => savedEntry = le)
            .Returns(Task.CompletedTask);
        var mockLogger = new Mock<ILogger<ReminderService>>();
        IReminderService service = new ReminderService(context, mockLogEntryService.Object, mockLogger.Object);
        var logDate = DateTime.Today.AddDays(-2);

        // Act
        await service.CompleteReminderAsync(1, new ReminderCompletion
        {
            LogDescription = "Oil and filter changed",
            LogDate = logDate,
            Cost = 89.50m,
            SpeedometerReading = 19850,
            Notes = "5W-30 synthetic"
        });

        // Assert
        Assert.NotNull(savedEntry);
        Assert.Equal(1, savedEntry.VehicleId);
        Assert.Equal("Oil and filter changed", savedEntry.Description);
        Assert.Equal(logDate, savedEntry.Date);
        Assert.Equal(89.50m, savedEntry.Cost);
        Assert.Equal(19850m, savedEntry.SpeedometerReading);
        Assert.Equal("5W-30 synthetic", savedEntry.Notes);
        Assert.Equal("Maintenance", savedEntry.Type);
    }

    [Fact]
    public async Task CompleteReminderAsync_ScheduleNext_CopiesRecurrenceAndSetsDueValues()
    {
        // Arrange
        using var context = GetDbContext();
        var recurring = new Reminder
        {
            VehicleId = 1,
            Description = "Annual service",
            DueDate = DateTime.Today,
            Type = "maintenance",
            IsRecurring = true,
            RecurrenceIntervalDays = 365,
            RecurrenceIntervalSpeedometerUnits = 250
        };
        context.Reminders.Add(recurring);
        await context.SaveChangesAsync();
        var mockLogEntryService = new Mock<ILogEntryService>();
        mockLogEntryService.Setup(x => x.AddAsync(It.IsAny<LogEntry>())).Returns(Task.CompletedTask);
        var mockLogger = new Mock<ILogger<ReminderService>>();
        IReminderService service = new ReminderService(context, mockLogEntryService.Object, mockLogger.Object);
        var nextDueDate = DateTime.Today.AddDays(365);

        // Act
        await service.CompleteReminderAsync(recurring.Id, new ReminderCompletion
        {
            LogDescription = "Completed: Annual service",
            LogDate = DateTime.Today,
            SpeedometerReading = 1000,
            ScheduleNext = true,
            NextDueDate = nextDueDate,
            NextDueSpeedometerReading = 1250
        });

        // Assert
        var next = await context.Reminders.SingleAsync(r => r.Description == "Annual service" && !r.IsCompleted);
        Assert.NotEqual(recurring.Id, next.Id);
        Assert.Equal(1, next.VehicleId);
        Assert.Equal("maintenance", next.Type);
        Assert.True(next.IsRecurring);
        Assert.Equal(365, next.RecurrenceIntervalDays);
        Assert.Equal(250m, next.RecurrenceIntervalSpeedometerUnits);
        Assert.Equal(nextDueDate, next.DueDate);
        Assert.Equal(1250m, next.DueSpeedometerReading);
        Assert.True((await context.Reminders.FindAsync(recurring.Id))!.IsCompleted);
    }

    [Fact]
    public async Task CompleteReminderAsync_WithoutScheduleNext_DoesNotCreateReminder()
    {
        // Arrange
        using var context = GetDbContext();
        var mockLogEntryService = new Mock<ILogEntryService>();
        mockLogEntryService.Setup(x => x.AddAsync(It.IsAny<LogEntry>())).Returns(Task.CompletedTask);
        var mockLogger = new Mock<ILogger<ReminderService>>();
        IReminderService service = new ReminderService(context, mockLogEntryService.Object, mockLogger.Object);

        // Act
        await service.CompleteReminderAsync(1, new ReminderCompletion
        {
            LogDescription = "Completed oil change",
            LogDate = DateTime.Today,
            ScheduleNext = false
        });

        // Assert
        Assert.Equal(2, await context.Reminders.CountAsync());
        Assert.Single(await context.Reminders.Where(r => r.Description == "Oil Change").ToListAsync());
    }

    public static IEnumerable<object?[]> InvalidCompletions() => new[]
    {
        new object?[] { 1, null },
        new object?[] { 1, new ReminderCompletion { LogDescription = "   ", LogDate = DateTime.Today } },
        new object?[] { 1, new ReminderCompletion { LogDescription = "Done", LogDate = DateTime.Today, Cost = -5 } },
        new object?[] { 1, new ReminderCompletion { LogDescription = "Done", LogDate = DateTime.Today, SpeedometerReading = -1 } },
        new object?[] { 1, new ReminderCompletion { LogDescription = "Done", LogDate = DateTime.Today, ScheduleNext = true } },
        new object?[] { 1, new ReminderCompletion { LogDescription = "Done", LogDate = DateTime.Today, NextDueDate = DateTime.Today.AddDays(30) } },
        new object?[] { 1, new ReminderCompletion { LogDescription = "Done", LogDate = DateTime.Today, NextDueSpeedometerReading = 100 } },
        new object?[] { 1, new ReminderCompletion { LogDescription = "Done", LogDate = DateTime.Today, ScheduleNext = true, NextDueDate = DateTime.Today.AddDays(30), NextDueSpeedometerReading = -1 } },
        new object?[] { 0, new ReminderCompletion { LogDescription = "Done", LogDate = DateTime.Today } },
    };

    [Theory]
    [MemberData(nameof(InvalidCompletions))]
    public async Task CompleteReminderAsync_WithInvalidRequest_ThrowsArgumentExceptionAndSavesNothing(int reminderId, ReminderCompletion? completion)
    {
        // Arrange
        using var context = GetDbContext();
        var mockLogEntryService = new Mock<ILogEntryService>();
        var mockLogger = new Mock<ILogger<ReminderService>>();
        IReminderService service = new ReminderService(context, mockLogEntryService.Object, mockLogger.Object);

        // Act & Assert
        await Assert.ThrowsAsync<ArgumentException>(() => service.CompleteReminderAsync(reminderId, completion!));
        Assert.False((await context.Reminders.FindAsync(1))!.IsCompleted);
        Assert.Equal(2, await context.Reminders.CountAsync());
        mockLogEntryService.Verify(x => x.AddAsync(It.IsAny<LogEntry>()), Times.Never);
    }

    [Fact]
    public async Task CompleteReminderAsync_AlreadyCompleted_ThrowsInvalidOperationException()
    {
        // Arrange
        using var context = GetDbContext();
        (await context.Reminders.FindAsync(1))!.IsCompleted = true;
        await context.SaveChangesAsync();
        var mockLogEntryService = new Mock<ILogEntryService>();
        var mockLogger = new Mock<ILogger<ReminderService>>();
        IReminderService service = new ReminderService(context, mockLogEntryService.Object, mockLogger.Object);

        // Act & Assert
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.CompleteReminderAsync(1, new ReminderCompletion { LogDescription = "Done", LogDate = DateTime.Today }));
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData(0, null)]
    [InlineData(-30, null)]
    [InlineData(null, 0)]
    [InlineData(null, -250)]
    [InlineData(365, 0)]
    public async Task AddReminderAsync_RecurringWithInvalidInterval_ThrowsArgumentException(int? days, int? units)
    {
        // Arrange
        using var context = GetDbContext();
        var mockLogEntryService = new Mock<ILogEntryService>();
        var mockLogger = new Mock<ILogger<ReminderService>>();
        IReminderService service = new ReminderService(context, mockLogEntryService.Object, mockLogger.Object);
        var reminder = new Reminder
        {
            VehicleId = 1,
            Description = "Annual service",
            DueDate = DateTime.Today.AddDays(30),
            Type = "maintenance",
            IsRecurring = true,
            RecurrenceIntervalDays = days,
            RecurrenceIntervalSpeedometerUnits = units
        };

        // Act & Assert
        await Assert.ThrowsAsync<ArgumentException>(() => service.AddReminderAsync(reminder));
        Assert.Equal(2, await context.Reminders.CountAsync());
    }

    [Theory]
    [InlineData(365, null)]
    [InlineData(null, 250)]
    [InlineData(365, 250)]
    public async Task AddReminderAsync_RecurringWithValidInterval_SavesIntervals(int? days, int? units)
    {
        // Arrange
        using var context = GetDbContext();
        var mockLogEntryService = new Mock<ILogEntryService>();
        var mockLogger = new Mock<ILogger<ReminderService>>();
        IReminderService service = new ReminderService(context, mockLogEntryService.Object, mockLogger.Object);
        var reminder = new Reminder
        {
            VehicleId = 1,
            Description = "Annual service",
            DueDate = DateTime.Today.AddDays(30),
            Type = "maintenance",
            IsRecurring = true,
            RecurrenceIntervalDays = days,
            RecurrenceIntervalSpeedometerUnits = units
        };

        // Act
        await service.AddReminderAsync(reminder);

        // Assert
        var saved = await context.Reminders.SingleAsync(r => r.Description == "Annual service");
        Assert.True(saved.IsRecurring);
        Assert.Equal(days, saved.RecurrenceIntervalDays);
        Assert.Equal((decimal?)units, saved.RecurrenceIntervalSpeedometerUnits);
    }

    [Fact]
    public async Task AddReminderAsync_NonRecurring_ClearsIntervals()
    {
        // Arrange
        using var context = GetDbContext();
        var mockLogEntryService = new Mock<ILogEntryService>();
        var mockLogger = new Mock<ILogger<ReminderService>>();
        IReminderService service = new ReminderService(context, mockLogEntryService.Object, mockLogger.Object);
        var reminder = new Reminder
        {
            VehicleId = 1,
            Description = "One-off repair",
            DueDate = DateTime.Today.AddDays(30),
            Type = "repair",
            IsRecurring = false,
            RecurrenceIntervalDays = 365,
            RecurrenceIntervalSpeedometerUnits = 250
        };

        // Act
        await service.AddReminderAsync(reminder);

        // Assert
        var saved = await context.Reminders.SingleAsync(r => r.Description == "One-off repair");
        Assert.False(saved.IsRecurring);
        Assert.Null(saved.RecurrenceIntervalDays);
        Assert.Null(saved.RecurrenceIntervalSpeedometerUnits);
    }
}
