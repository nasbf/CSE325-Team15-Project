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

        public DbSet<Favorite> Favorites => Set<Favorite>();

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

            builder.Entity<Favorite>(favorite =>
            {
                // One favorite per user and recipe.
                favorite.HasKey(f => new { f.UserId, f.RecipeId });
                favorite.HasIndex(f => f.RecipeId);

                // Deleting a user or a recipe removes the favorites that point at it.
                favorite.HasOne<IdentityUser>()
                    .WithMany()
                    .HasForeignKey(f => f.UserId)
                    .OnDelete(DeleteBehavior.Cascade);
                favorite.HasOne<Recipe>()
                    .WithMany()
                    .HasForeignKey(f => f.RecipeId)
                    .OnDelete(DeleteBehavior.Cascade);
            });
        }
    }
}
