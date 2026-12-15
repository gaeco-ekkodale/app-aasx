// Copyright (c) 2025 Ekkodale GmbH. All rights reserved.
//
// This file is part of the gaeco platform system.
//
// Use of this file is governed by the terms of the license
// in LICENSE.md at the root of this repository.
// Unauthorized copying, modification, distribution, or use of this file,
// via any medium, is strictly prohibited except as expressly permitted
// under that license.

namespace Gaeco.Aasx.Domain.UseCases;

public enum UseCaseState
{
    /// <summary>The graph projection has not yet learned which use cases are assigned.</summary>
    Listing,

    /// <summary>No use case is assigned to the app.</summary>
    Missing,

    /// <summary>Several use cases are assigned and the request names none.</summary>
    Choose,

    /// <summary>The request names a use case that is not assigned to the app.</summary>
    NotAssigned,

    Ok,
}

/// <summary>A use case assigned to the app; the name is the id while the use case topic does not know it.</summary>
public sealed record AssignedUseCase(Guid Id, string Name);

/// <summary>The use case a request works in, chosen from the use cases assigned to the app.</summary>
/// <param name="Requested">The use case the request names (<c>?useCase=</c>); null when it names none.</param>
/// <param name="Assigned">The use cases assigned to the app, ordered by name.</param>
public sealed record UseCaseResolution(string? Requested, Guid? Id, string? Name, UseCaseState State, IReadOnlyList<AssignedUseCase> Assigned)
{
    /// <summary>
    /// The named use case when it is assigned; without a name the only assigned one. Exactly one
    /// match counts.
    /// </summary>
    /// <param name="listed">Whether the assigned use cases are known yet.</param>
    public static UseCaseResolution Resolve(string? requested, bool listed, IEnumerable<AssignedUseCase> assigned)
    {
        var list = assigned.OrderBy(u => u.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        requested = string.IsNullOrWhiteSpace(requested) ? null : requested.Trim();

        if (requested is not null)
        {
            var match = Guid.TryParse(requested, out var id) ? list.FirstOrDefault(u => u.Id == id) : null;
            return match is not null
                ? new(requested, match.Id, match.Name, UseCaseState.Ok, list)
                : new(requested, null, null, listed ? UseCaseState.NotAssigned : UseCaseState.Listing, list);
        }

        return list.Count switch
        {
            1 => new(null, list[0].Id, list[0].Name, UseCaseState.Ok, list),
            0 => new(null, null, null, listed ? UseCaseState.Missing : UseCaseState.Listing, list),
            _ => new(null, null, null, UseCaseState.Choose, list),
        };
    }

    /// <summary>Why the app cannot work with it, in German for the UI; null when it can.</summary>
    public string? Problem => State switch
    {
        UseCaseState.Listing => "Die zugewiesenen Use Cases werden noch gelesen.",
        UseCaseState.Missing => "Der App ist kein Use Case zugewiesen.",
        UseCaseState.Choose => "Bitte einen Use Case wählen.",
        UseCaseState.NotAssigned => $"Der Use Case {Requested} ist der App nicht zugewiesen.",
        _ => null,
    };
}

/// <summary>The use case of the current request, among the use cases assigned to the app right now.</summary>
public interface IAasUseCase
{
    UseCaseResolution Current { get; }
}

/// <summary>A read or write needs the use case, and it is not there (yet) or not assigned.</summary>
public sealed class UseCaseNotReadyException(UseCaseResolution resolution)
    : Exception($"AASX kann hier nicht arbeiten: {resolution.Problem}")
{
    public UseCaseResolution Resolution { get; } = resolution;
}

public static class AasUseCaseExtensions
{
    /// <summary>The id of the use case.</summary>
    /// <exception cref="UseCaseNotReadyException">No use case is chosen, or it is not assigned.</exception>
    public static Guid RequireId(this IAasUseCase useCase) =>
        useCase.Current is { State: UseCaseState.Ok, Id: { } id } ? id : throw new UseCaseNotReadyException(useCase.Current);

    /// <summary>Checks right before sending that <paramref name="useCaseId"/> is still the request's assigned use case.</summary>
    /// <exception cref="UseCaseNotReadyException">It is no longer assigned.</exception>
    public static void RequireAssigned(this IAasUseCase useCase, Guid useCaseId)
    {
        var current = useCase.Current;
        if (current.State != UseCaseState.Ok || current.Id != useCaseId)
            throw new UseCaseNotReadyException(current.Id is null
                ? current
                : current with { Requested = useCaseId.ToString("D"), Id = null, Name = null, State = UseCaseState.NotAssigned });
    }
}
