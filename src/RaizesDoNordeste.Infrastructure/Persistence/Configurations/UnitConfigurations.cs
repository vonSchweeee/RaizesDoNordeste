using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RaizesDoNordeste.Domain.Goals;
using RaizesDoNordeste.Domain.Orders;
using RaizesDoNordeste.Domain.Units;
using RaizesDoNordeste.Infrastructure.Persistence.Converters;

namespace RaizesDoNordeste.Infrastructure.Persistence.Configurations;

public sealed class UnitConfiguration : IEntityTypeConfiguration<Unit>
{
    public void Configure(EntityTypeBuilder<Unit> builder)
    {
        builder.ToTable("units");
        builder.HasKey(unit => unit.Id);
        builder.Property(unit => unit.Code).HasMaxLength(20);
        builder.HasIndex(unit => unit.Code).IsUnique();
        builder.Property(unit => unit.Name).HasMaxLength(120);
        builder.Property(unit => unit.City).HasMaxLength(80);
        builder.Property(unit => unit.State).HasMaxLength(2).IsFixedLength();
        builder.Property(unit => unit.TimeZoneId).HasMaxLength(64);
        builder.PrimitiveCollection(unit => unit.AcceptedChannels)
            .HasColumnType("text[]")
            .ElementType(element => element.HasConversion<UpperSnakeEnumConverter<OrderChannel>>());
    }
}

public sealed class UnitGoalConfiguration : IEntityTypeConfiguration<UnitGoal>
{
    public void Configure(EntityTypeBuilder<UnitGoal> builder)
    {
        builder.ToTable("unit_goals", table =>
        {
            table.HasCheckConstraint("ck_unit_goals_month", "month BETWEEN 1 AND 12");
            table.HasCheckConstraint("ck_unit_goals_targets", "revenue_target >= 0 AND orders_target >= 0");
        });
        builder.HasKey(goal => new { goal.UnitId, goal.Year, goal.Month });
        builder.HasOne<Unit>().WithMany().HasForeignKey(goal => goal.UnitId).OnDelete(DeleteBehavior.Restrict);
    }
}
