using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Product = Arbiter.CommandQuery.EntityFramework.Tests.Data.Entities.Product;

namespace Arbiter.CommandQuery.EntityFramework.Tests.Data.Mapping;

public class ProductMap : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> builder)
    {
        builder.ToTable("Product", "dbo", tableBuilder => tableBuilder.IsTemporal(temporal =>
        {
            temporal.UseHistoryTable("ProductHistory", "dbo");
            temporal.HasPeriodStart(nameof(Product.PeriodStart));
            temporal.HasPeriodEnd(nameof(Product.PeriodEnd));
        }));

        builder.HasKey(t => t.Id);

        builder.Property(t => t.Id)
            .HasColumnName("Id")
            .ValueGeneratedOnAdd();

        builder.Property(t => t.Name)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(t => t.Description)
            .HasMaxLength(255);

        builder.Property(t => t.Price)
            .HasColumnType("decimal(18,2)");

        builder.Property(t => t.Created)
            .HasDefaultValueSql("(sysutcdatetime())");

        builder.Property(t => t.CreatedBy)
            .HasMaxLength(100);

        builder.Property(t => t.Updated)
            .HasDefaultValueSql("(sysutcdatetime())");

        builder.Property(t => t.UpdatedBy)
            .HasMaxLength(100);

        builder.Property(t => t.RowVersion)
            .HasConversion<byte[]>()
            .IsRowVersion()
            .IsConcurrencyToken()
            .ValueGeneratedOnAddOrUpdate();
    }
}
