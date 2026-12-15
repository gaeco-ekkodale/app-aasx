// Copyright (c) 2025 Ekkodale GmbH. All rights reserved.
//
// This file is part of the gaeco platform system.
//
// Use of this file is governed by the terms of the license
// in LICENSE.md at the root of this repository.
// Unauthorized copying, modification, distribution, or use of this file,
// via any medium, is strictly prohibited except as expressly permitted
// under that license.

using Gaeco.Aasx.Domain.Models;
using Gaeco.Access.Projection;
using Gaeco.Graph.Projection;
using Gaeco.Ontology.Projection;
using Gaeco.UseCase.Projection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Gaeco.Aasx.Infrastructure;

/// <summary>
/// The projections of the use case, graph, ontology and access topics (written only by their
/// packages), the check-in audit of the app and its pending BaSyx deletions.
/// </summary>
public class AasxDbContext(DbContextOptions<AasxDbContext> options) : DbContext(options)
{
    public const string UseCaseTablePrefix = "usecase_";
    public const string GraphTablePrefix = "graph_";
    public const string OntologyTablePrefix = "ontology_";
    public const string AccessTablePrefix = "access_";

    public DbSet<AasCheckIn> CheckIns => Set<AasCheckIn>();

    public DbSet<PendingBasyxDeletion> PendingBasyxDeletions => Set<PendingBasyxDeletion>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyUseCaseProjection(UseCaseTablePrefix);
        modelBuilder.ApplyGraphProjection(GraphTablePrefix);
        modelBuilder.ApplyOntologyProjection(OntologyTablePrefix);
        modelBuilder.ApplyAccessProjection(AccessTablePrefix);

        var checkIn = modelBuilder.Entity<AasCheckIn>();
        checkIn.ToTable("aas_check_in");
        checkIn.HasKey(c => c.Id);
        checkIn.Property(c => c.Id).HasColumnName("id").UseIdentityAlwaysColumn();
        checkIn.Property(c => c.UseCaseId).HasColumnName("use_case_id");
        checkIn.Property(c => c.ElementId).HasColumnName("element_id");
        checkIn.Property(c => c.AasNodeId).HasColumnName("aas_node_id");
        checkIn.Property(c => c.AasId).HasColumnName("aas_id");
        checkIn.Property(c => c.GlobalAssetId).HasColumnName("global_asset_id");
        checkIn.Property(c => c.IdShort).HasColumnName("id_short");
        checkIn.Property(c => c.ContentHash).HasColumnName("content_hash");
        checkIn.Property(c => c.FileName).HasColumnName("file_name");
        checkIn.Property(c => c.FileSize).HasColumnName("file_size");
        checkIn.Property(c => c.Status).HasColumnName("status");
        checkIn.Property(c => c.BasyxAction).HasColumnName("basyx_action");
        checkIn.Property(c => c.BatchId).HasColumnName("batch_id");
        checkIn.Property(c => c.EventCount).HasColumnName("event_count");
        checkIn.Property(c => c.Actor).HasColumnName("actor");
        checkIn.Property(c => c.CreatedAt).HasColumnName("created_at");
        checkIn.HasIndex(c => c.AasNodeId);

        var deletion = modelBuilder.Entity<PendingBasyxDeletion>();
        deletion.ToTable("aas_basyx_deletion");
        deletion.HasKey(d => d.Id);
        deletion.Property(d => d.Id).HasColumnName("id").UseIdentityAlwaysColumn();
        deletion.Property(d => d.UseCaseId).HasColumnName("use_case_id");
        deletion.Property(d => d.BatchId).HasColumnName("batch_id");
        deletion.Property(d => d.AasNodeId).HasColumnName("aas_node_id");
        deletion.Property(d => d.AasId).HasColumnName("aas_id");
        deletion.Property(d => d.Actor).HasColumnName("actor");
        deletion.Property(d => d.CreatedAt).HasColumnName("created_at");
        deletion.Property(d => d.Attempts).HasColumnName("attempts");
        deletion.Property(d => d.LastError).HasColumnName("last_error");
        deletion.HasIndex(d => new { d.UseCaseId, d.BatchId });
        deletion.HasIndex(d => d.AasNodeId);
    }
}

/// <summary>For <c>dotnet ef</c> only: the model without a running service.</summary>
public sealed class AasxDbContextDesignTimeFactory : IDesignTimeDbContextFactory<AasxDbContext>
{
    public AasxDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<AasxDbContext>().UseNpgsql("Host=localhost;Database=aasx").Options);
}
