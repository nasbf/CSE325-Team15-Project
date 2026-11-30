using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Recipefy.Models;

namespace Recipefy.Data
{
    public class ApplicationDbContext : IdentityDbContext<IdentityUser>
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }

        public DbSet<Recipe> Recipes => Set<Recipe>();

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);

            builder.Entity<Recipe>(recipe =>
            {
                recipe.Property(r => r.Slug).HasMaxLength(120);
                recipe.Property(r => r.Title).HasMaxLength(100);
                recipe.Property(r => r.Description).HasMaxLength(500);
                recipe.Property(r => r.Category).HasMaxLength(30);
                recipe.Property(r => r.ImageUrl).HasMaxLength(2000);

                recipe.HasIndex(r => r.Slug).IsUnique();
                recipe.HasIndex(r => r.OwnerId);

                // A recipe belongs to one user; deleting the user deletes their recipes.
                recipe.HasOne<IdentityUser>()
                    .WithMany()
                    .HasForeignKey(r => r.OwnerId)
                    .OnDelete(DeleteBehavior.Cascade);
            });
        }
    }
}
