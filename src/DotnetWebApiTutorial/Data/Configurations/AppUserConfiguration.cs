using DotnetWebApiTutorial.Models.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DotnetWebApiTutorial.Data.Configurations;

public class AppUserConfiguration : IEntityTypeConfiguration<AppUser>
{
    public void Configure(EntityTypeBuilder<AppUser> builder)
    {
        builder.Property(u => u.FirstName).HasColumnName("first_name").HasMaxLength(255).IsRequired();
        builder.Property(u => u.LastName).HasColumnName("last_name").HasMaxLength(255).IsRequired();
    }
}
