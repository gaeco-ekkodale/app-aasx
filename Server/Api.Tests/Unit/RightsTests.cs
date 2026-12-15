// Copyright (c) 2025 Ekkodale GmbH. All rights reserved.
//
// This file is part of the gaeco platform system.
//
// Use of this file is governed by the terms of the license
// in LICENSE.md at the root of this repository.
// Unauthorized copying, modification, distribution, or use of this file,
// via any medium, is strictly prohibited except as expressly permitted
// under that license.

using System.Security.Claims;
using Gaeco.Aasx.Api.Authorization;
using Gaeco.Aasx.Api.Services;
using Gaeco.Aasx.Domain.Aas;
using Gaeco.Access.Contracts;
using Gaeco.Access.Projection;

namespace Gaeco.Aasx.Api.Tests.Unit;

public class RightsTests
{
    [Fact]
    public void Roles_AreTheClientRolesOfTheApp()
    {
        var user = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim("resource_access", """{"app-aasx":{"roles":["user","admin"]},"core-instance":{"roles":["editor"]}}"""),
        ], "test"));

        AppRoles.Of(user, "app-aasx").ShouldBe(["user", "admin"], ignoreOrder: true);
        AppRoles.Of(user, "app-other").ShouldBeEmpty();
        AppRoles.Of(new ClaimsPrincipal(new ClaimsIdentity([new Claim("resource_access", "no json")])), "app-aasx").ShouldBeEmpty();
    }

    [Fact]
    public void MissingWrite_ListsThePropertiesWithoutWrite()
    {
        var missing = UserRights.MissingWrite(
        [
            new PropertyAccessRight(AasVocabulary.AasId, AccessRights.Write),
            new PropertyAccessRight(AasVocabulary.ContentHash, AccessRights.Read),
        ], [AasVocabulary.AasId, AasVocabulary.ContentHash, AasVocabulary.Name]);

        missing.ShouldBe([AasVocabulary.ContentHash, AasVocabulary.Name]);
        missing.Select(UserRights.Label).ShouldBe(["contentHash", "Name"]);
    }
}
