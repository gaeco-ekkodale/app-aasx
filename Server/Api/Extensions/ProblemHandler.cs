// Copyright (c) 2025 Ekkodale GmbH. All rights reserved.
//
// This file is part of the gaeco platform system.
//
// Use of this file is governed by the terms of the license
// in LICENSE.md at the root of this repository.
// Unauthorized copying, modification, distribution, or use of this file,
// via any medium, is strictly prohibited except as expressly permitted
// under that license.

using Gaeco.Aasx.Api.Messaging;
using Gaeco.Aasx.Domain.UseCases;
using Confluent.Kafka;
using Microsoft.AspNetCore.Diagnostics;

namespace Gaeco.Aasx.Api.Extensions;

/// <summary>
/// Answers what the app cannot do with a German detail for the UI: 409 for a use case that is not
/// chosen or not assigned, 503 while none is assigned or the broker did not take a change.
/// </summary>
public sealed class ProblemHandler(IProblemDetailsService problems, ILogger<ProblemHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken cancellationToken)
    {
        var detail = exception switch
        {
            UseCaseNotReadyException notReady => notReady.Message,
            BatchOutcomeUnknownException => "Ob die Änderung in gaeco angekommen ist, ist unklar. Bitte prüfen und gegebenenfalls wiederholen.",
            KafkaException => "Die Änderung konnte nicht an gaeco übergeben werden (Kafka nicht erreichbar). Bitte später erneut versuchen.",
            _ => null,
        };
        if (detail is null)
            return false;

        if (exception is not UseCaseNotReadyException)
            logger.LogError(exception, "Request {Path} failed at the broker.", context.Request.Path);

        var (status, title) = exception is UseCaseNotReadyException { Resolution.State: UseCaseState.Choose or UseCaseState.NotAssigned }
            ? (StatusCodes.Status409Conflict, "Conflict")
            : (StatusCodes.Status503ServiceUnavailable, "Service Unavailable");
        context.Response.StatusCode = status;
        return await problems.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            Exception = exception,
            ProblemDetails = { Status = status, Title = title, Detail = detail },
        });
    }
}
