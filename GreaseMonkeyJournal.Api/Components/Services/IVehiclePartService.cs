using GreaseMonkeyJournal.Api.Components.Models;

namespace GreaseMonkeyJournal.Api.Components.Services;

/// <summary>
/// Provides contract for managing <see cref="VehiclePart"/> records, which capture the parts and
/// consumables (part number, supplier, last price, quantity per service) used for a vehicle.
/// </summary>
/// <remarks>
/// All operations are asynchronous and align with the Entity Framework Core change tracking model
/// used throughout the application. Parts are always scoped to a single owning vehicle.
/// </remarks>
public interface IVehiclePartService
{
    /// <summary>
    /// Retrieves all parts belonging to the specified vehicle, sorted by name and then by identifier.
    /// </summary>
    /// <param name="vehicleId">The owning vehicle's identifier. Must be a positive integer.</param>
    /// <returns>A list of <see cref="VehiclePart"/> entities; empty when none exist.</returns>
    /// <exception cref="ArgumentException">Thrown when <paramref name="vehicleId"/> is less than or equal to zero.</exception>
    Task<List<VehiclePart>> GetByVehicleIdAsync(int vehicleId);

    /// <summary>
    /// Retrieves a single part by its unique identifier.
    /// </summary>
    /// <param name="id">The part identifier. Must be a positive integer.</param>
    /// <returns>The matching <see cref="VehiclePart"/>, or null when not found.</returns>
    /// <exception cref="ArgumentException">Thrown when <paramref name="id"/> is less than or equal to zero.</exception>
    Task<VehiclePart?> GetByIdAsync(int id);

    /// <summary>
    /// Adds a new part to the database.
    /// </summary>
    /// <param name="part">The part to persist. Its <see cref="VehiclePart.Id"/> is populated on success.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="part"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when the name is empty or the price or quantity is negative.</exception>
    Task AddAsync(VehiclePart part);

    /// <summary>
    /// Updates an existing part. Succeeds silently when the part does not exist.
    /// </summary>
    /// <param name="part">The part with updated values; must have a valid <see cref="VehiclePart.Id"/>.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="part"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when the name is empty or the price or quantity is negative.</exception>
    Task UpdateAsync(VehiclePart part);

    /// <summary>
    /// Removes a part by its identifier. Succeeds silently when the part does not exist.
    /// </summary>
    /// <param name="id">The part identifier. Must be a positive integer.</param>
    /// <exception cref="ArgumentException">Thrown when <paramref name="id"/> is less than or equal to zero.</exception>
    Task DeleteAsync(int id);
}
