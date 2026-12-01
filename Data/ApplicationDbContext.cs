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
        public DbSet<RecipeEntity> Recipes => Set<RecipeEntity>();
        public DbSet<RecipeIngredient> RecipeIngredients => Set<RecipeIngredient>();
        public DbSet<ShoppingList> ShoppingLists => Set<ShoppingList>();
        public DbSet<ShoppingListItem> ShoppingListItems => Set<ShoppingListItem>();

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);

            builder.Entity<Ingredient>()
                .HasIndex(ingredient => ingredient.Name)
                .IsUnique();

            builder.Entity<RecipeEntity>()
                .ToTable("Recipes")
                .HasMany(recipe => recipe.Ingredients)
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
        }
    }
}