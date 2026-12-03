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

        public DbSet<Ingredient> Ingredients => Set<Ingredient>();
        public DbSet<Recipe> Recipes => Set<Recipe>();
        public DbSet<RecipeIngredient> RecipeIngredients => Set<RecipeIngredient>();
        public DbSet<ShoppingList> ShoppingLists => Set<ShoppingList>();
        public DbSet<ShoppingListItem> ShoppingListItems => Set<ShoppingListItem>();
        public DbSet<Favorite> Favorites => Set<Favorite>();

        public DbSet<MealPlanEntry> MealPlan => Set<MealPlanEntry>();

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);

            builder.Entity<Ingredient>()
                .HasIndex(ingredient => ingredient.Name)
                .IsUnique();

            builder.Entity<Recipe>(recipe =>
            {
                recipe.Property(r => r.Slug).HasMaxLength(120);
                recipe.Property(r => r.Title).HasMaxLength(100);
                recipe.Property(r => r.Description).HasMaxLength(500);
                recipe.Property(r => r.Category).HasMaxLength(30);
                recipe.Property(r => r.ImageUrl).HasMaxLength(2000);

                recipe.HasIndex(r => r.Slug).IsUnique();
                recipe.HasIndex(r => r.OwnerId);
                recipe.HasOne<IdentityUser>()
                    .WithMany()
                    .HasForeignKey(r => r.OwnerId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            builder.Entity<Recipe>()
                .HasMany(recipe => recipe.RecipeIngredients)
                .WithOne(recipeIngredient => recipeIngredient.Recipe)
                .HasForeignKey(recipeIngredient => recipeIngredient.RecipeId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.Entity<RecipeIngredient>()
                .HasOne(recipeIngredient => recipeIngredient.Ingredient)
                .WithMany(ingredient => ingredient.RecipeIngredients)
                .HasForeignKey(recipeIngredient => recipeIngredient.IngredientId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<ShoppingListItem>()
                .HasOne(item => item.ShoppingList)
                .WithMany(shoppingList => shoppingList.Items)
                .HasForeignKey(item => item.ShoppingListId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.Entity<ShoppingListItem>()
                .HasOne(item => item.Ingredient)
                .WithMany(ingredient => ingredient.ShoppingListItems)
                .HasForeignKey(item => item.IngredientId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<ShoppingList>()
                .HasOne<IdentityUser>()
                .WithMany()
                .HasForeignKey(shoppingList => shoppingList.OwnerId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.Entity<ShoppingList>()
                .HasIndex(shoppingList => shoppingList.OwnerId);

            builder.Entity<Favorite>(favorite =>
            {
                favorite.HasKey(f => new { f.UserId, f.RecipeId });
                favorite.HasIndex(f => f.RecipeId);
                favorite.HasOne<IdentityUser>()
                    .WithMany()
                    .HasForeignKey(f => f.UserId)
                    .OnDelete(DeleteBehavior.Cascade);
                favorite.HasOne<Recipe>()
                    .WithMany()
                    .HasForeignKey(f => f.RecipeId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            builder.Entity<MealPlanEntry>(entry =>
            {
                // One recipe per user, day and meal.
                entry.HasKey(e => new { e.UserId, e.Date, e.Slot });
                entry.Property(e => e.Slot).HasConversion<string>().HasMaxLength(20);
                entry.HasIndex(e => e.RecipeId);

                // Deleting a user or a recipe removes the plan entries that point at it.
                entry.HasOne<IdentityUser>()
                    .WithMany()
                    .HasForeignKey(e => e.UserId)
                    .OnDelete(DeleteBehavior.Cascade);
                entry.HasOne<Recipe>()
                    .WithMany()
                    .HasForeignKey(e => e.RecipeId)
                    .OnDelete(DeleteBehavior.Cascade);
            });
        }
    }
}
