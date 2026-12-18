using System.Text;
using GreaseMonkeyJournal.Api.Components.Models;
using GreaseMonkeyJournal.Api.Components.Services;
using Moq;

namespace GreaseMonkeyJournal.Tests.Services;

public class LogExportServiceTests
{
    private const string SingleHeader = "Date,Type,Description,Cost,Speedometer Reading,Notes\r\n";
    private const string AllHeader = "Date,Vehicle,Type,Description,Cost,Speedometer Reading,Notes\r\n";

    private readonly Mock<ILogEntryService> _logEntryService = new();
    private readonly Mock<IVehicleService> _vehicleService = new();

    private LogExportService CreateService() => new(_logEntryService.Object, _vehicleService.Object);

    private static Vehicle KmVehicle() => new()
    {
        Id = 1, Make = "Toyota", Model = "Corolla", Registration = "ABC123",
        VehicleType = VehicleType.Car, SpeedometerType = SpeedometerType.KM
    };

    // Returns the single data row (without header and trailing CRLF) for one entry
    private string SingleRow(LogEntry entry, bool includeVehicleColumn = false)
    {
        var csv = CreateService().BuildCsv(new[] { entry }, includeVehicleColumn);
        var header = includeVehicleColumn ? AllHeader : SingleHeader;
        Assert.StartsWith(header, csv);
        Assert.EndsWith("\r\n", csv);
        return csv.Substring(header.Length, csv.Length - header.Length - 2);
    }

    [Fact]
    public void BuildCsv_SingleVehicle_WritesHeaderWithoutVehicleColumn()
    {
        var csv = CreateService().BuildCsv(Array.Empty<LogEntry>(), includeVehicleColumn: false);

        Assert.Equal(SingleHeader, csv);
    }

    [Fact]
    public void BuildCsv_AllVehicles_WritesHeaderWithVehicleColumn()
    {
        var csv = CreateService().BuildCsv(Array.Empty<LogEntry>(), includeVehicleColumn: true);

        Assert.Equal(AllHeader, csv);
    }

    [Fact]
    public void BuildCsv_QuotesAndGuardsFields_ProducesExactOutput()
    {
        var entry = new LogEntry
        {
            Date = null,
            Type = "Maintenance",
            Description = "Oil, filter \"OEM\"",
            Notes = "=SUM(A1)",
            Cost = 1234.5m,
            SpeedometerReading = 12345m,
            Vehicle = KmVehicle()
        };

        var csv = CreateService().BuildCsv(new[] { entry }, includeVehicleColumn: false);

        Assert.Equal(
            "Date,Type,Description,Cost,Speedometer Reading,Notes\r\n" +
            ",Maintenance,\"Oil, filter \"\"OEM\"\"\",1234.50,12345 km,'=SUM(A1)\r\n",
            csv);
    }

    [Fact]
    public void BuildCsv_AllVehicles_SortsByDateAscendingAndFormatsVehicle()
    {
        var vehicle = KmVehicle();
        var entries = new[]
        {
            new LogEntry { Date = new DateTime(2025, 3, 1), Type = "Repair", Description = "Later", Vehicle = vehicle },
            new LogEntry { Date = new DateTime(2024, 1, 15), Type = "Maintenance", Description = "Earlier", Vehicle = vehicle }
        };

        var csv = CreateService().BuildCsv(entries, includeVehicleColumn: true);
        var lines = csv.Split("\r\n");

        Assert.Equal("2024-01-15,Toyota Corolla (ABC123),Maintenance,Earlier,0.00,,", lines[1]);
        Assert.Equal("2025-03-01,Toyota Corolla (ABC123),Repair,Later,0.00,,", lines[2]);
    }

    [Fact]
    public void BuildCsv_UndatedEntriesFirst_AndTiesKeepInputOrder()
    {
        var entries = new[]
        {
            new LogEntry { Date = new DateTime(2024, 5, 1), Description = "B" },
            new LogEntry { Date = null, Description = "Undated" },
            new LogEntry { Date = new DateTime(2024, 5, 1), Description = "C" },
            new LogEntry { Date = new DateTime(2024, 1, 1), Description = "A" }
        };

        var csv = CreateService().BuildCsv(entries, includeVehicleColumn: false);
        var descriptions = csv.Split("\r\n").Skip(1).Where(l => l.Length > 0).Select(l => l.Split(',')[2]).ToList();

        Assert.Equal(new[] { "Undated", "A", "B", "C" }, descriptions);
    }

    [Fact]
    public void BuildCsv_Date_FormattedAsIsoDate()
    {
        var row = SingleRow(new LogEntry { Date = new DateTime(2024, 7, 9, 14, 30, 0) });

        Assert.StartsWith("2024-07-09,", row);
    }

    [Fact]
    public void BuildCsv_NullDate_WritesEmptyField()
    {
        var row = SingleRow(new LogEntry { Date = null });

        Assert.Equal(",,,0.00,,", row);
    }

    [Fact]
    public void BuildCsv_VehicleWithoutIdentifier_WritesMakeAndModelOnly()
    {
        var vehicle = new Vehicle { Make = "Honda", Model = "Civic", Registration = "" };

        var row = SingleRow(new LogEntry { Vehicle = vehicle }, includeVehicleColumn: true);

        Assert.Equal(",Honda Civic,,,0.00,,", row);
    }

    [Fact]
    public void BuildCsv_NullVehicle_WritesEmptyVehicleField()
    {
        var row = SingleRow(new LogEntry { Vehicle = null, SpeedometerReading = 100m }, includeVehicleColumn: true);

        Assert.Equal(",,,,0.00,,", row);
    }

    [Fact]
    public void BuildCsv_TypeDescriptionNotes_WrittenRaw_NullNotesEmpty()
    {
        var row = SingleRow(new LogEntry { Type = "Repair", Description = "Brake pads", Notes = null });

        Assert.Equal(",Repair,Brake pads,0.00,,", row);
    }

    [Fact]
    public void BuildCsv_NullTypeAndDescription_WriteEmptyFields()
    {
        var row = SingleRow(new LogEntry { Type = null!, Description = null!, Notes = "Note" });

        Assert.Equal(",,,0.00,,Note", row);
    }

    [Theory]
    [InlineData("1234.5", "1234.50")]
    [InlineData("0", "0.00")]
    [InlineData("1234567.891", "1234567.89")]
    [InlineData("-50", "-50.00")]
    public void BuildCsv_Cost_FormattedWithTwoDecimalsInvariant(string cost, string expected)
    {
        var row = SingleRow(new LogEntry { Cost = decimal.Parse(cost, System.Globalization.CultureInfo.InvariantCulture) });

        Assert.Equal($",,,{expected},,", row);
    }

    [Fact]
    public void BuildCsv_Cost_IgnoresCurrentCulture()
    {
        var original = System.Globalization.CultureInfo.CurrentCulture;
        try
        {
            System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("sv-SE");
            var row = SingleRow(new LogEntry { Cost = 1234.5m, SpeedometerReading = 250.5m, Vehicle = KmVehicle() });

            Assert.Equal(",,,1234.50,250.5 km,", row);
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = original;
        }
    }

    [Fact]
    public void BuildCsv_Reading_KmVehicle_WritesKmUnit()
    {
        var row = SingleRow(new LogEntry { SpeedometerReading = 12345m, Vehicle = KmVehicle() });

        Assert.Equal(",,,0.00,12345 km,", row);
    }

    [Fact]
    public void BuildCsv_Reading_HoursVehicle_WritesHourUnit()
    {
        var vehicle = new Vehicle { Make = "John Deere", Model = "X350", SpeedometerType = SpeedometerType.Hours };

        var row = SingleRow(new LogEntry { SpeedometerReading = 250.5m, Vehicle = vehicle });

        Assert.Equal(",,,0.00,250.5 h,", row);
    }

    [Fact]
    public void BuildCsv_Reading_NoneSpeedometerType_WritesEmpty()
    {
        var vehicle = new Vehicle { Make = "Trailer", Model = "T1", SpeedometerType = SpeedometerType.None };

        var row = SingleRow(new LogEntry { SpeedometerReading = 100m, Vehicle = vehicle });

        Assert.Equal(",,,0.00,,", row);
    }

    [Fact]
    public void BuildCsv_Reading_NullReading_WritesEmpty()
    {
        var row = SingleRow(new LogEntry { SpeedometerReading = null, Vehicle = KmVehicle() });

        Assert.Equal(",,,0.00,,", row);
    }

    [Fact]
    public void BuildCsv_FieldWithComma_IsQuoted()
    {
        var row = SingleRow(new LogEntry { Description = "Oil, filter" });

        Assert.Equal(",,\"Oil, filter\",0.00,,", row);
    }

    [Fact]
    public void BuildCsv_FieldWithQuote_IsQuotedAndQuotesDoubled()
    {
        var row = SingleRow(new LogEntry { Description = "6\" hose" });

        Assert.Equal(",,\"6\"\" hose\",0.00,,", row);
    }

    [Theory]
    [InlineData("Line1\nLine2")]
    [InlineData("Line1\r\nLine2")]
    [InlineData("Line1\rLine2")]
    public void BuildCsv_FieldWithNewline_IsQuoted(string notes)
    {
        var csv = CreateService().BuildCsv(new[] { new LogEntry { Notes = notes } }, includeVehicleColumn: false);

        Assert.Equal(SingleHeader + $",,,0.00,,\"{notes}\"\r\n", csv);
    }

    [Fact]
    public void BuildCsv_PlainField_IsNotQuoted()
    {
        var row = SingleRow(new LogEntry { Description = "Oil change" });

        Assert.Equal(",,Oil change,0.00,,", row);
    }

    [Theory]
    [InlineData("=1+1")]
    [InlineData("+1")]
    [InlineData("-1")]
    [InlineData("@SUM(A1)")]
    [InlineData("\tcmd")]
    public void BuildCsv_InjectionTrigger_PrefixesApostrophe(string value)
    {
        var entry = new LogEntry { Type = value, Description = value, Notes = value };

        var row = SingleRow(entry);
        var guarded = "'" + value;

        Assert.Equal($",{guarded},{guarded},0.00,,{guarded}", row);
    }

    // The Vehicle field is trimmed before the guard, so leading whitespace triggers cannot reach it
    [Theory]
    [InlineData("=1+1")]
    [InlineData("+1")]
    [InlineData("-1")]
    [InlineData("@SUM(A1)")]
    public void BuildCsv_InjectionTrigger_InVehicle_PrefixesApostrophe(string make)
    {
        var entry = new LogEntry { Vehicle = new Vehicle { Make = make, Model = "M", SpeedometerType = SpeedometerType.None } };

        var row = SingleRow(entry, includeVehicleColumn: true);

        Assert.Equal($",'{make} M,,,0.00,,", row);
    }

    [Fact]
    public void BuildCsv_InjectionTrigger_CarriageReturn_PrefixesApostropheThenQuotes()
    {
        var row = SingleRow(new LogEntry { Notes = "\rcmd" });

        Assert.Equal(",,,0.00,,\"'\rcmd\"", row);
    }

    [Fact]
    public void BuildCsv_InjectionGuard_AppliedBeforeQuoting()
    {
        var row = SingleRow(new LogEntry { Description = "=HYPERLINK(\"x\",\"y\")" });

        Assert.Equal(",,\"'=HYPERLINK(\"\"x\"\",\"\"y\"\")\",0.00,,", row);
    }

    [Fact]
    public void BuildCsv_NegativeCost_IsNotGuarded()
    {
        var row = SingleRow(new LogEntry { Cost = -10m });

        Assert.Equal(",,,-10.00,,", row);
    }

    [Fact]
    public void GetFileName_SanitisesMakeAndModel()
    {
        var name = CreateService().GetFileName(new Vehicle { Make = "John Deere", Model = "X350/R" }, new DateTime(2026, 12, 18));

        Assert.Equal("John-Deere-X350R-maintenance-log-2026-12-18.csv", name);
    }

    [Fact]
    public void GetFileName_NullVehicle_ReturnsAllVehiclesName()
    {
        var name = CreateService().GetFileName(null, new DateTime(2026, 12, 18));

        Assert.Equal("maintenance-logs-2026-12-18.csv", name);
    }

    [Fact]
    public void GetFileName_CollapsesWhitespaceTrimsDashesAndKeepsUnicodeLetters()
    {
        var name = CreateService().GetFileName(new Vehicle { Make = "  Västerås \t Motor ", Model = "-Model_1-" }, new DateTime(2026, 1, 2));

        Assert.Equal("Västerås-Motor-Model_1-maintenance-log-2026-01-02.csv", name);
    }

    [Fact]
    public void GetFileName_EmptyAfterSanitising_FallsBackToVehicle()
    {
        var name = CreateService().GetFileName(new Vehicle { Make = "///", Model = "" }, new DateTime(2026, 12, 18));

        Assert.Equal("vehicle-vehicle-maintenance-log-2026-12-18.csv", name);
    }

    [Fact]
    public async Task ExportAsync_UnknownVehicle_ReturnsNull()
    {
        _vehicleService.Setup(s => s.GetByIdAsync(999999)).ReturnsAsync((Vehicle?)null);

        var result = await CreateService().ExportAsync(999999);

        Assert.Null(result);
        _logEntryService.Verify(s => s.GetByVehicleIdAsync(It.IsAny<int>()), Times.Never);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task ExportAsync_NonPositiveVehicleId_ReturnsNullWithoutLookup(int vehicleId)
    {
        var result = await CreateService().ExportAsync(vehicleId);

        Assert.Null(result);
        _vehicleService.Verify(s => s.GetByIdAsync(It.IsAny<int>()), Times.Never);
        _logEntryService.Verify(s => s.GetByVehicleIdAsync(It.IsAny<int>()), Times.Never);
    }

    [Fact]
    public async Task ExportAsync_SingleVehicle_WritesBomAndVehicleFile()
    {
        var vehicle = KmVehicle();
        _vehicleService.Setup(s => s.GetByIdAsync(1)).ReturnsAsync(vehicle);
        _logEntryService.Setup(s => s.GetByVehicleIdAsync(1)).ReturnsAsync(new List<LogEntry>
        {
            new() { Date = new DateTime(2024, 1, 15), Type = "Maintenance", Description = "Byte av olja å", Vehicle = vehicle }
        });

        var result = await CreateService().ExportAsync(1);

        Assert.NotNull(result);
        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, result!.Content.Take(3).ToArray());
        Assert.Equal("text/csv; charset=utf-8", result.ContentType);
        Assert.Equal($"Toyota-Corolla-maintenance-log-{DateTime.Today:yyyy-MM-dd}.csv", result.FileName);
        var text = Encoding.UTF8.GetString(result.Content, 3, result.Content.Length - 3);
        Assert.Equal(SingleHeader + "2024-01-15,Maintenance,Byte av olja å,0.00,,\r\n", text);
    }

    [Fact]
    public async Task ExportAsync_ArchivedVehicle_IsStillExported()
    {
        var vehicle = KmVehicle();
        vehicle.IsArchived = true;
        _vehicleService.Setup(s => s.GetByIdAsync(1)).ReturnsAsync(vehicle);
        _logEntryService.Setup(s => s.GetByVehicleIdAsync(1)).ReturnsAsync(new List<LogEntry>
        {
            new() { Date = new DateTime(2024, 1, 15), Type = "Repair", Description = "Brakes", Vehicle = vehicle }
        });

        var result = await CreateService().ExportAsync(1);

        Assert.NotNull(result);
        Assert.Equal(SingleHeader + "2024-01-15,Repair,Brakes,0.00,,\r\n", Encoding.UTF8.GetString(result!.Content, 3, result.Content.Length - 3));
    }

    [Fact]
    public async Task ExportAsync_SingleVehicleWithoutEntries_ReturnsHeaderOnly()
    {
        _vehicleService.Setup(s => s.GetByIdAsync(1)).ReturnsAsync(KmVehicle());
        _logEntryService.Setup(s => s.GetByVehicleIdAsync(1)).ReturnsAsync(new List<LogEntry>());

        var result = await CreateService().ExportAsync(1);

        Assert.NotNull(result);
        Assert.Equal(SingleHeader, Encoding.UTF8.GetString(result!.Content, 3, result.Content.Length - 3));
    }

    [Fact]
    public async Task ExportAsync_AllVehicles_UsesGetAllAndVehicleColumn()
    {
        _logEntryService.Setup(s => s.GetAllAsync()).ReturnsAsync(new List<LogEntry>
        {
            new() { Date = new DateTime(2024, 1, 15), Type = "Repair", Description = "Brakes", Vehicle = KmVehicle() }
        });

        var result = await CreateService().ExportAsync(null);

        Assert.NotNull(result);
        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, result!.Content.Take(3).ToArray());
        Assert.Equal($"maintenance-logs-{DateTime.Today:yyyy-MM-dd}.csv", result.FileName);
        var text = Encoding.UTF8.GetString(result.Content, 3, result.Content.Length - 3);
        Assert.Equal(AllHeader + "2024-01-15,Toyota Corolla (ABC123),Repair,Brakes,0.00,,\r\n", text);
        _vehicleService.Verify(s => s.GetByIdAsync(It.IsAny<int>()), Times.Never);
    }
}
