using DotnetWebApiTutorial.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DotnetWebApiTutorial.Data.Configurations;

public class CustomerConfiguration : IEntityTypeConfiguration<Customer>
{
    public void Configure(EntityTypeBuilder<Customer> builder)
    {
        builder.ToTable("customers");

        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).HasColumnName("id").ValueGeneratedOnAdd();

        builder.Property(c => c.FirstName).HasColumnName("first_name").HasMaxLength(255).IsRequired();
        builder.Property(c => c.LastName).HasColumnName("last_name").HasMaxLength(255).IsRequired();
        builder.Property(c => c.Telephone).HasColumnName("telephone").HasMaxLength(50).IsRequired();
        builder.Property(c => c.Email).HasColumnName("email").HasMaxLength(255).IsRequired();
        builder.Property(c => c.Address).HasColumnName("address").HasMaxLength(255).IsRequired();

        builder.HasIndex(c => c.Email).IsUnique();
    }
}
