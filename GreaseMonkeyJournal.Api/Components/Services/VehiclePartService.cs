using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using GreaseMonkeyJournal.Api.Components.Models;
using GreaseMonkeyJournal.Api.Components.DbContext;

namespace GreaseMonkeyJournal.Api.Components.Services;

/// <summary>
/// Concrete implementation of <see cref="IVehiclePartService"/> backed by Entity Framework Core.
/// </summary>
/// <remarks>
/// Mirrors <see cref="VehicleInfoCardService"/>: constructor dependency validation, structured logging,
/// defensive error handling, and load-and-copy updates to avoid relationship-tracking conflicts.
/// </remarks>
public class VehiclePartService : IVehiclePartService
{
    private readonly VehicleLogDbContext _context;
    private readonly ILogger<VehiclePartService> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="VehiclePartService"/> class.
    /// </summary>
    /// <param name="context">The Entity Framework database context.</param>
    /// <param name="logger">The logger used for diagnostic output.</param>
    /// <exception cref="ArgumentNullException">Thrown when any dependency is null.</exception>
    public VehiclePartService(VehicleLogDbContext context, ILogger<VehiclePartService> logger)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <inheritdoc />
    async Task<List<VehiclePart>> IVehiclePartService.GetByVehicleIdAsync(int vehicleId)
    {
        if (vehicleId <= 0)
        {
            throw new ArgumentException("Vehicle ID must be a positive integer.", nameof(vehicleId));
        }

        try
        {
            var parts = await _context.VehicleParts
                .Where(p => p.VehicleId == vehicleId)
                .OrderBy(p => p.Name)
                .ThenBy(p => p.Id)
                .ToListAsync();
            return parts;
        }
        catch (Exception ex) when (!(ex is ArgumentException))
        {
            _logger.LogError(ex, "Failed to retrieve parts for vehicle ID {VehicleId}", vehicleId);
            throw new InvalidOperationException($"Failed to retrieve parts for vehicle ID {vehicleId} from the database.", ex);
        }
    }

    /// <inheritdoc />
    async Task<VehiclePart?> IVehiclePartService.GetByIdAsync(int id)
    {
        if (id <= 0)
        {
            throw new ArgumentException("Part ID must be a positive integer.", nameof(id));
        }

        try
        {
            return await _context.VehicleParts.FindAsync(id);
        }
        catch (Exception ex) when (!(ex is ArgumentException))
        {
            _logger.LogError(ex, "Failed to retrieve part with ID {PartId}", id);
            throw new InvalidOperationException($"Failed to retrieve part with ID {id} from the database.", ex);
        }
    }

    /// <inheritdoc />
    async Task IVehiclePartService.AddAsync(VehiclePart part)
    {
        if (part == null)
        {
            throw new ArgumentNullException(nameof(part));
        }

        Validate(part);

        _logger.LogInformation("Adding part '{Name}' for vehicle ID {VehicleId}", part.Name, part.VehicleId);
        try
        {
            part.Vehicle = null; // avoid relationship tracking conflicts
            _context.VehicleParts.Add(part);
            await _context.SaveChangesAsync();
            _logger.LogInformation("Successfully added part with ID {PartId}", part.Id);
        }
        catch (DbUpdateException ex)
        {
            _logger.LogError(ex, "Database constraint violation while adding part for vehicle ID {VehicleId}", part.VehicleId);
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to add part for vehicle ID {VehicleId}", part.VehicleId);
            throw new InvalidOperationException("Failed to add the part to the database.", ex);
        }
    }

    /// <inheritdoc />
    async Task IVehiclePartService.UpdateAsync(VehiclePart part)
    {
        if (part == null)
        {
            throw new ArgumentNullException(nameof(part));
        }

        Validate(part);

        _logger.LogInformation("Updating part with ID {PartId}", part.Id);
        try
        {
            // Load-and-copy rather than DbSet.Update, for the same reasons as VehicleInfoCardService.
            var existing = await _context.VehicleParts.FindAsync(part.Id);
            if (existing == null)
            {
                _logger.LogWarning("Attempted to update non-existent part with ID {PartId}", part.Id);
                return;
            }

            existing.VehicleId = part.VehicleId;
            existing.Name = part.Name;
            existing.PartNumber = part.PartNumber;
            existing.Supplier = part.Supplier;
            existing.LastPrice = part.LastPrice;
            existing.QuantityPerService = part.QuantityPerService;
            existing.Unit = part.Unit;
            existing.Notes = part.Notes;

            await _context.SaveChangesAsync();
            _logger.LogInformation("Successfully updated part with ID {PartId}", part.Id);
        }
        catch (DbUpdateException ex)
        {
            _logger.LogError(ex, "Database constraint violation while updating part with ID {PartId}", part.Id);
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to update part with ID {PartId}", part.Id);
            throw new InvalidOperationException("Failed to update the part in the database.", ex);
        }
    }

    /// <inheritdoc />
    async Task IVehiclePartService.DeleteAsync(int id)
    {
        if (id <= 0)
        {
            throw new ArgumentException("Part ID must be a positive integer.", nameof(id));
        }

        _logger.LogInformation("Attempting to delete part with ID {PartId}", id);
        try
        {
            var part = await _context.VehicleParts.FindAsync(id);
            if (part != null)
            {
                _context.VehicleParts.Remove(part);
                await _context.SaveChangesAsync();
                _logger.LogInformation("Successfully deleted part with ID {PartId}", id);
            }
            else
            {
                _logger.LogWarning("Attempted to delete non-existent part with ID {PartId}", id);
            }
        }
        catch (DbUpdateException ex)
        {
            _logger.LogError(ex, "Database constraint violation while deleting part with ID {PartId}", id);
            throw;
        }
        catch (Exception ex) when (!(ex is ArgumentException))
        {
            _logger.LogError(ex, "Failed to delete part with ID {PartId}", id);
            throw new InvalidOperationException($"Failed to delete part with ID {id} from the database.", ex);
        }
    }

    private static void Validate(VehiclePart part)
    {
        if (string.IsNullOrWhiteSpace(part.Name))
        {
            throw new ArgumentException("Part name is required.", nameof(part));
        }

        if (part.LastPrice < 0)
        {
            throw new ArgumentException("Last price cannot be negative.", nameof(part));
        }

        if (part.QuantityPerService < 0)
        {
            throw new ArgumentException("Quantity per service cannot be negative.", nameof(part));
        }
    }
}
