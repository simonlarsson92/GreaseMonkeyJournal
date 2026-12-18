using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace GreaseMonkeyJournal.Api.Components.Models;

/// <summary>
/// A part or consumable used when servicing a <see cref="Vehicle"/>, such as an oil filter or
/// engine oil. Captures what to reorder: part number, supplier, last price and quantity per service.
/// </summary>
public class VehiclePart
{
    /// <summary>Database identifier for the part.</summary>
    public int Id { get; set; }

    /// <summary>Identifier of the owning vehicle.</summary>
    [Required]
    public int VehicleId { get; set; }

    /// <summary>Name of the part or consumable (e.g. "Engine oil", "Oil filter").</summary>
    [Required]
    [MaxLength(100)]
    public string Name { get; set; } = string.Empty;

    /// <summary>Manufacturer or supplier part number (e.g. "5W30-5L").</summary>
    [MaxLength(100)]
    public string? PartNumber { get; set; }

    /// <summary>Where the part is usually bought (e.g. "Biltema").</summary>
    [MaxLength(100)]
    public string? Supplier { get; set; }

    /// <summary>Price paid the last time the part was bought.</summary>
    [Range(0, double.MaxValue, ErrorMessage = "Last price cannot be negative.")]
    public decimal? LastPrice { get; set; }

    /// <summary>Quantity used per service, in <see cref="Unit"/> (e.g. 4.5).</summary>
    [Range(0, double.MaxValue, ErrorMessage = "Quantity per service cannot be negative.")]
    public decimal? QuantityPerService { get; set; }

    /// <summary>Unit for <see cref="QuantityPerService"/> (e.g. "L", "pcs").</summary>
    [MaxLength(20)]
    public string? Unit { get; set; }

    /// <summary>Free-form notes about the part.</summary>
    [MaxLength(2000)]
    public string? Notes { get; set; }

    /// <summary>Navigation property for the related vehicle.</summary>
    [ForeignKey(nameof(VehicleId))]
    public Vehicle? Vehicle { get; set; }
}
