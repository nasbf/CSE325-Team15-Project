using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Recipefy.Models;

namespace Recipefy.Data;

/// <summary>
/// Demo data for development: four cooks who share one password and ten recipes each (eight public, two private).
/// Runs on startup when <c>Database:Seed</c> is on (it is in appsettings.Development.json) and only fills in what
/// is missing, so restarting never duplicates anything and never touches an account that already has recipes.
/// </summary>
public static class SeedData
{
    public const string Password = "Qwerty12345.";

    private record Cook(string UserName, string Email, SeedRecipe[] Recipes);

    private record SeedRecipe(
        string Title,
        string Category,
        int Minutes,
        int Servings,
        string Description,
        string[] Ingredients,
        string[] Steps,
        bool IsPublic = true,
        string? Image = null);

    public static async Task InitializeAsync(IServiceProvider serviceProvider)
    {
        var db = serviceProvider.GetRequiredService<ApplicationDbContext>();
        var users = serviceProvider.GetRequiredService<UserManager<IdentityUser>>();

        await db.Database.MigrateAsync();

        foreach (var cook in Cooks)
        {
            var user = await users.FindByEmailAsync(cook.Email);
            if (user is null)
            {
                user = new IdentityUser { UserName = cook.UserName, Email = cook.Email, EmailConfirmed = true };
                var result = await users.CreateAsync(user, Password);
                if (!result.Succeeded)
                {
                    throw new InvalidOperationException(
                        $"Could not seed {cook.Email}: {string.Join(", ", result.Errors.Select(error => error.Description))}");
                }
            }

            // look for any recipes of this cook
            if (await db.Recipes.AnyAsync(recipe => recipe.OwnerId == user.Id))
            {
                continue; // already seeded (or the cook has their own recipes)
            }

            // The first recipe is the newest, so every cook's dashboard opens on their best dish.
            var now = DateTime.UtcNow;
            db.Recipes.AddRange(cook.Recipes.Select((recipe, index) => new Recipe
            {
                OwnerId = user.Id,
                Slug = RecipeService.Slugify(recipe.Title),
                Title = recipe.Title,
                Description = recipe.Description,
                Category = recipe.Category,
                Minutes = recipe.Minutes,
                Servings = recipe.Servings,
                ImageUrl = recipe.Image,
                IsPublic = recipe.IsPublic,
                Ingredients = [.. recipe.Ingredients],
                Instructions = [.. recipe.Steps],
                CreatedAt = now.AddHours(-index),
            }));
            await db.SaveChangesAsync();
        }

        await SeedIngredientListAsync(db);
    }

    private static async Task SeedIngredientListAsync(ApplicationDbContext db)
    {
        var recipe = await db.Recipes.SingleOrDefaultAsync(recipe => recipe.Slug == "huevos-rancheros");
        if (recipe is null || await db.RecipeIngredients.AnyAsync(item => item.RecipeId == recipe.Id))
        {
            return;
        }

        var ingredients = new (string Name, string DisplayText, decimal Quantity, string Unit)[]
        {
            ("Corn tortillas", "4 corn tortillas", 4, "pieces"),
            ("Egg", "4 eggs", 4, "pieces"),
            ("Crushed tomatoes", "1 can (400 g) crushed tomatoes", 400, "g"),
            ("Chipotle in adobo", "1 chipotle in adobo", 1, "piece"),
            ("Onion", "1/2 onion, diced", 0.5m, "piece"),
            ("Garlic", "2 cloves garlic", 2, "cloves")
        };

        foreach (var seed in ingredients)
        {
            var ingredient = await db.Ingredients.SingleOrDefaultAsync(item => item.Name == seed.Name);
            if (ingredient is null)
            {
                ingredient = new Ingredient { Name = seed.Name };
                db.Ingredients.Add(ingredient);
            }

            db.RecipeIngredients.Add(new RecipeIngredient
            {
                Recipe = recipe,
                Ingredient = ingredient,
                DisplayText = seed.DisplayText,
                Quantity = seed.Quantity,
                Unit = seed.Unit
            });
        }

        await db.SaveChangesAsync();
    }

    private static readonly Cook[] Cooks =
    [
        new("santi", "santi.chaparro280@gmail.com",
        [
            new("Huevos rancheros", "Breakfast", 25, 2,
                "Crispy tortillas, runny eggs and a smoky tomato sauce.",
                ["4 corn tortillas", "4 eggs", "1 can (400 g) crushed tomatoes", "1 chipotle in adobo", "1/2 onion, diced", "2 cloves garlic", "Oil, salt and cilantro"],
                ["Simmer the onion, garlic, tomatoes and chipotle for 10 minutes, then blend until smooth.", "Fry the tortillas in a little oil until crisp.", "Fry the eggs sunny side up.", "Layer tortillas, sauce and eggs, and finish with cilantro."]),
            new("Arepas con queso", "Breakfast", 30, 4,
                "Golden corn cakes stuffed with melty cheese.",
                ["2 cups pre-cooked white corn flour", "2 1/2 cups warm water", "1 tsp salt", "1 tbsp butter, melted", "200 g mozzarella, sliced"],
                ["Mix the flour, water, salt and butter and rest for 5 minutes.", "Shape into 8 thick discs.", "Cook on a lightly oiled griddle for 6 minutes per side until golden.", "Split open and stuff with cheese while hot."]),
            new("Ajiaco bogotano", "Dinner", 90, 6,
                "The hearty Colombian chicken and potato soup, with all the toppings.",
                ["2 chicken breasts", "1 kg mixed potatoes (criolla, pastusa and sabanera)", "3 corn cobs, halved", "2 tbsp dried guascas", "1 onion", "Capers, cream, avocado and rice to serve"],
                ["Simmer the chicken with the onion and salt for 25 minutes, then shred it.", "Add the potatoes, corn and guascas to the broth and cook until the potatoes fall apart.", "Return the chicken to the pot and season.", "Serve with capers, cream, avocado and rice."]),
            new("Chicken fajita bowls", "Dinner", 35, 4,
                "Peppers, onions and spiced chicken over rice.",
                ["500 g chicken breast, sliced", "2 bell peppers, sliced", "1 red onion, sliced", "2 tbsp fajita seasoning", "2 cups cooked rice", "Lime, sour cream and cilantro"],
                ["Toss the chicken with the seasoning.", "Sear the chicken in a hot pan for 6 minutes and set aside.", "Cook the peppers and onion until charred at the edges.", "Build bowls with rice, chicken and vegetables, and top with lime, sour cream and cilantro."]),
            new("Fresh mango salsa", "Snack", 15, 6,
                "Sweet, sharp and perfect with chips.",
                ["2 ripe mangoes, diced", "1/2 red onion, minced", "1 jalapeño, minced", "Juice of 2 limes", "Handful of cilantro", "Pinch of salt"],
                ["Combine the mango, onion, jalapeño and cilantro.", "Stir in the lime juice and salt.", "Chill for 10 minutes before serving."]),
            new("Tres leches cake", "Dessert", 60, 12,
                "A light sponge soaked in three kinds of milk.",
                ["1 cup flour", "1 tsp baking powder", "5 eggs, separated", "1 cup sugar", "1 can condensed milk", "1 can evaporated milk", "1 cup heavy cream", "Whipped cream to top"],
                ["Beat the yolks with 3/4 cup sugar, fold in the flour and baking powder, then fold in the whipped whites.", "Bake at 175°C for 30 minutes and let it cool.", "Poke the cake all over and pour over the three milks mixed together.", "Chill for 4 hours and top with whipped cream."]),
            new("Limonada de coco", "Drinks", 10, 4,
                "Creamy, icy coconut limeade.",
                ["1 cup coconut cream", "1/2 cup lime juice", "1/3 cup sugar", "3 cups ice", "1 cup cold water"],
                ["Add everything to a blender.", "Blend until thick and frothy.", "Serve straight away over more ice."]),
            new("Black bean quesadillas", "Lunch", 20, 2,
                "A quick, crunchy lunch with a spicy bean filling.",
                ["4 flour tortillas", "1 can black beans, drained", "1 cup shredded cheese", "1 tsp cumin", "Hot sauce", "Salsa to serve"],
                ["Mash the beans with the cumin and hot sauce.", "Spread over two tortillas and add the cheese.", "Cover with the other tortillas and toast in a dry pan for 3 minutes per side.", "Cut into wedges and serve with salsa."]),
            new("Abuela's empanadas", "Dinner", 75, 8,
                "The family recipe, baked until the edges blister.",
                ["500 g flour", "250 g butter", "500 g ground beef", "2 onions, diced", "2 boiled potatoes, diced", "Cumin, paprika and salt", "1 egg for brushing"],
                ["Make the dough with the flour, butter and cold water and rest it for 30 minutes.", "Cook the beef with the onions and spices and fold in the potatoes.", "Cut circles of dough, fill them and crimp the edges.", "Brush with egg and bake at 200°C for 25 minutes."],
                IsPublic: false),
            new("Midnight hot chocolate", "Drinks", 10, 2,
                "Thick, dark and not meant to be shared.",
                ["2 cups whole milk", "80 g dark chocolate", "1 tbsp cocoa powder", "1 tbsp sugar", "Pinch of cinnamon", "Pinch of salt"],
                ["Warm the milk with the cocoa, sugar, cinnamon and salt.", "Whisk in the chocolate until melted.", "Pour into two mugs."],
                IsPublic: false),
        ]),
        new("maureyes", "maureyes.dev@gmail.com",
        [
            new("Fluffy buttermilk pancakes", "Breakfast", 25, 4,
                "Tall, tender pancakes for slow mornings.",
                ["2 cups flour", "2 tbsp sugar", "2 tsp baking powder", "1/2 tsp baking soda", "2 cups buttermilk", "2 eggs", "4 tbsp melted butter"],
                ["Whisk the dry ingredients together.", "Whisk the buttermilk, eggs and butter, then fold into the dry mix, leaving a few lumps.", "Cook 1/3 cup scoops on a buttered griddle until bubbles form, then flip.", "Serve with maple syrup."],
                Image: "/recipes/pancakes.webp"),
            new("Avocado toast with chili crisp", "Breakfast", 10, 1,
                "Thick sourdough, creamy avocado and a little heat.",
                ["1 thick slice sourdough", "1/2 ripe avocado", "1 tsp chili crisp", "Squeeze of lemon", "Flaky salt"],
                ["Toast the bread until deeply golden.", "Mash the avocado with the lemon and salt and spread it on top.", "Finish with the chili crisp."]),
            new("Greek chickpea salad", "Lunch", 15, 4,
                "Crunchy, salty and bright, and better the next day.",
                ["2 cans chickpeas, drained", "1 cucumber, diced", "2 tomatoes, diced", "1/2 red onion, sliced", "100 g feta", "Olives", "Olive oil, red wine vinegar and oregano"],
                ["Combine the chickpeas, cucumber, tomatoes, onion and olives.", "Whisk the oil, vinegar and oregano and toss through.", "Crumble the feta on top."],
                Image: "/recipes/green-salad.webp"),
            new("Garlic butter shrimp pasta", "Dinner", 25, 3,
                "A weeknight pasta that feels like a restaurant dish.",
                ["300 g linguine", "400 g shrimp, peeled", "4 tbsp butter", "5 cloves garlic, sliced", "Red pepper flakes", "Lemon and parsley"],
                ["Boil the pasta and save a cup of the water.", "Melt the butter and cook the garlic and pepper flakes for a minute, then add the shrimp for 3 minutes.", "Toss in the pasta with a splash of pasta water.", "Finish with lemon juice and parsley."],
                Image: "/recipes/hero-pasta.webp"),
            new("Slow cooker pulled pork", "Dinner", 480, 8,
                "Set it in the morning, shred it at dinner time.",
                ["2 kg pork shoulder", "3 tbsp brown sugar", "2 tbsp smoked paprika", "1 tbsp garlic powder", "1 cup apple cider vinegar", "Buns and slaw to serve"],
                ["Rub the pork with the sugar, paprika, garlic powder and salt.", "Cook in the slow cooker with the vinegar on low for 8 hours.", "Shred with two forks and stir through the juices.", "Pile onto buns with slaw."]),
            new("Salted caramel brownies", "Dessert", 50, 12,
                "Fudgy brownies with ribbons of caramel.",
                ["200 g dark chocolate", "150 g butter", "1 cup sugar", "3 eggs", "3/4 cup flour", "1/2 cup caramel sauce", "Flaky salt"],
                ["Melt the chocolate and butter, then stir in the sugar and eggs.", "Fold in the flour and pour into a lined tin.", "Swirl the caramel through the batter and sprinkle with salt.", "Bake at 175°C for 28 minutes and cool before slicing."]),
            new("Spiced apple cider", "Drinks", 30, 6,
                "Your kitchen will smell wonderful.",
                ["1 liter apple cider", "3 cinnamon sticks", "5 cloves", "1 orange, sliced", "2 tbsp maple syrup"],
                ["Put everything in a pot.", "Simmer gently for 20 minutes.", "Strain into mugs."]),
            new("Crispy roasted chickpeas", "Snack", 35, 4,
                "The crunchy snack that disappears from the tray.",
                ["2 cans chickpeas, drained and dried", "2 tbsp olive oil", "1 tsp smoked paprika", "1/2 tsp garlic powder", "Salt"],
                ["Toss the chickpeas with the oil and spices.", "Roast at 220°C for 25 to 30 minutes, shaking the tray halfway.", "Eat while still warm and crunchy."]),
            new("Family BBQ sauce", "Dinner", 40, 10,
                "The one we never write down for anyone else.",
                ["1 cup ketchup", "1/4 cup molasses", "1/4 cup apple cider vinegar", "2 tbsp Worcestershire sauce", "1 tbsp smoked paprika", "1 tsp mustard powder"],
                ["Combine everything in a saucepan.", "Simmer on low for 30 minutes, stirring now and then.", "Cool and keep in the fridge for up to two weeks."],
                IsPublic: false),
            new("Late night ramen upgrade", "Dinner", 15, 1,
                "Instant noodles, but make it a meal.",
                ["1 pack instant ramen", "1 egg", "1 tsp sesame oil", "1 spring onion, sliced", "1 tsp soy sauce", "Chili flakes"],
                ["Cook the noodles with half the seasoning packet.", "Drop in the egg for the last 3 minutes, and keep the yolk soft.", "Finish with the sesame oil, soy sauce, spring onion and chili flakes."],
                IsPublic: false),
        ]),
        new("lmvt", "lmvt.07@gmail.com",
        [
            new("Overnight oats with berries", "Breakfast", 10, 2,
                "Mix it tonight, eat it tomorrow.",
                ["1 cup rolled oats", "1 cup milk", "1/2 cup Greek yogurt", "1 tbsp chia seeds", "1 tbsp honey", "1 cup mixed berries"],
                ["Stir the oats, milk, yogurt, chia and honey together.", "Cover and chill overnight.", "Top with the berries before serving."]),
            new("Shakshuka", "Breakfast", 30, 3,
                "Eggs poached in a spiced tomato and pepper sauce.",
                ["1 onion, diced", "1 red pepper, diced", "3 cloves garlic", "1 can (800 g) tomatoes", "1 tsp cumin", "1 tsp paprika", "6 eggs", "Feta and parsley"],
                ["Soften the onion and pepper in oil, then add the garlic and spices.", "Add the tomatoes and simmer for 12 minutes.", "Make wells in the sauce and crack in the eggs.", "Cover and cook until the whites are set, then top with feta and parsley."]),
            new("Tomato basil soup", "Lunch", 40, 4,
                "Velvety and comforting, with a grilled cheese on the side.",
                ["1 kg ripe tomatoes", "1 onion", "3 cloves garlic", "2 cups vegetable stock", "Handful of basil", "2 tbsp olive oil", "Splash of cream"],
                ["Roast the tomatoes, onion and garlic at 200°C for 25 minutes.", "Blend with the stock and basil until smooth.", "Warm through and stir in the cream."],
                Image: "/recipes/tomato-soup.webp"),
            new("Chicken tikka masala", "Dinner", 60, 4,
                "Charred, tender chicken in a creamy spiced sauce.",
                ["600 g chicken thighs", "1 cup yogurt", "2 tbsp tikka masala paste", "1 onion", "1 can tomato purée", "1/2 cup cream", "Rice and naan to serve"],
                ["Marinate the chicken in the yogurt and half the paste for 30 minutes.", "Sear the chicken until charred and set aside.", "Cook the onion with the rest of the paste, then add the purée and simmer for 10 minutes.", "Stir in the cream and the chicken and cook for 10 more minutes."]),
            new("Lemon herb salmon", "Dinner", 25, 2,
                "A one-tray dinner with crisp edges.",
                ["2 salmon fillets", "1 lemon", "2 tbsp olive oil", "2 cloves garlic, minced", "Dill and parsley", "Salt and pepper"],
                ["Mix the oil, garlic, herbs and the zest and juice of the lemon.", "Spoon over the salmon on a lined tray.", "Roast at 200°C for 12 minutes."],
                Image: "/recipes/salmon-bowl.webp"),
            new("Classic banana bread", "Dessert", 70, 10,
                "The ripest bananas deserve this.",
                ["3 very ripe bananas", "1/3 cup melted butter", "3/4 cup sugar", "1 egg", "1 tsp baking soda", "1 1/2 cups flour", "Pinch of salt"],
                ["Mash the bananas and stir in the butter, sugar and egg.", "Fold in the baking soda, salt and flour.", "Pour into a loaf tin and bake at 175°C for 55 minutes."]),
            new("Mango lassi", "Drinks", 5, 2,
                "Cool, sweet and tangy.",
                ["1 cup ripe mango", "1 cup plain yogurt", "1/2 cup milk", "1 tbsp honey", "Pinch of cardamom"],
                ["Blend everything until smooth.", "Taste, adjust the honey and serve cold."]),
            new("Hummus with paprika oil", "Snack", 15, 6,
                "Silky hummus finished with warm spiced oil.",
                ["2 cans chickpeas", "1/3 cup tahini", "Juice of 1 lemon", "1 clove garlic", "3 tbsp ice water", "Olive oil and smoked paprika to finish"],
                ["Blend the chickpeas, tahini, lemon, garlic and a pinch of salt.", "Add the ice water a spoonful at a time until silky.", "Warm the oil with the paprika and spoon over the top."]),
            new("Mom's lasagna", "Dinner", 120, 8,
                "Layers of rich ragù and creamy béchamel.",
                ["12 lasagna sheets", "500 g ground beef", "1 jar tomato sauce", "1 onion, diced", "500 ml béchamel", "200 g mozzarella", "Parmesan"],
                ["Brown the beef with the onion and simmer in the sauce for 30 minutes.", "Layer the sheets, ragù, béchamel and mozzarella in a dish, repeating until everything is used.", "Top with Parmesan and bake at 180°C for 45 minutes.", "Rest for 15 minutes before cutting."],
                IsPublic: false),
            new("Peanut butter energy bites", "Snack", 20, 12,
                "No-bake bites for busy afternoons.",
                ["1 cup rolled oats", "1/2 cup peanut butter", "1/3 cup honey", "1/2 cup chocolate chips", "2 tbsp flaxseed"],
                ["Mix everything in a bowl.", "Chill for 15 minutes.", "Roll into 12 balls and keep in the fridge."],
                IsPublic: false),
        ]),
        new("nasbf", "nasbf@gmail.com",
        [
            new("Fluffy scrambled eggs", "Breakfast", 10, 2,
                "Low heat and patience make them creamy.",
                ["4 eggs", "1 tbsp butter", "2 tbsp milk", "Chives", "Salt and pepper"],
                ["Whisk the eggs with the milk and salt.", "Melt the butter on low heat and add the eggs.", "Stir slowly and take them off the heat while still glossy.", "Top with chives."]),
            new("Cinnamon French toast", "Breakfast", 20, 3,
                "Custardy in the middle and crisp outside.",
                ["6 slices thick bread", "3 eggs", "3/4 cup milk", "1 tsp cinnamon", "1 tsp vanilla", "Butter and maple syrup"],
                ["Whisk the eggs, milk, cinnamon and vanilla.", "Soak each slice for 20 seconds per side.", "Fry in butter until golden.", "Serve with syrup."]),
            new("Turkey club sandwich", "Lunch", 15, 2,
                "Triple decker, toothpick optional.",
                ["6 slices toast", "200 g sliced turkey", "4 slices bacon, cooked", "Lettuce and tomato", "Mayonnaise"],
                ["Spread mayonnaise on the toast.", "Layer turkey, bacon, lettuce and tomato across three slices per sandwich.", "Stack, cut into quarters and secure with picks."]),
            new("Beef and broccoli stir fry", "Dinner", 30, 4,
                "Better than takeout and ready in half an hour.",
                ["400 g flank steak, thinly sliced", "1 large head broccoli", "3 tbsp soy sauce", "1 tbsp oyster sauce", "1 tbsp cornstarch", "2 cloves garlic", "Rice to serve"],
                ["Toss the steak with 1 tbsp soy sauce and the cornstarch.", "Sear the beef in a very hot pan and set aside.", "Stir fry the broccoli and garlic, then return the beef with the remaining sauces and a splash of water.", "Serve over rice."]),
            new("Creamy mushroom risotto", "Dinner", 45, 4,
                "Worth every minute of stirring.",
                ["1 1/2 cups arborio rice", "300 g mushrooms, sliced", "1 onion, minced", "1 liter warm stock", "1/2 cup white wine", "Parmesan", "Butter"],
                ["Brown the mushrooms in butter and set aside.", "Soften the onion, toast the rice and add the wine.", "Add the stock a ladle at a time, stirring, for about 20 minutes.", "Stir in the mushrooms, Parmesan and a knob of butter."]),
            new("Chocolate chip cookies", "Dessert", 35, 24,
                "Crisp edges, soft centers, flaky salt on top.",
                ["2 1/4 cups flour", "1 tsp baking soda", "1 cup butter, softened", "3/4 cup sugar", "3/4 cup brown sugar", "2 eggs", "2 cups chocolate chips"],
                ["Cream the butter and both sugars, then beat in the eggs.", "Mix in the flour and baking soda, then fold in the chocolate.", "Scoop onto trays and bake at 190°C for 10 minutes."]),
            new("Iced matcha latte", "Drinks", 5, 1,
                "Smooth, grassy and just sweet enough.",
                ["2 tsp matcha", "1/4 cup hot water", "1 cup cold milk", "1 tbsp honey", "Ice"],
                ["Whisk the matcha with the hot water until frothy.", "Stir the honey into the milk and pour over ice.", "Top with the matcha."]),
            new("Loaded nachos", "Snack", 20, 4,
                "A sheet pan of everything good.",
                ["1 large bag tortilla chips", "2 cups shredded cheese", "1 can refried beans", "Jalapeños", "Sour cream, salsa and guacamole"],
                ["Spread the chips on a tray and dot with the beans.", "Cover with the cheese and jalapeños.", "Bake at 200°C for 8 minutes.", "Finish with sour cream, salsa and guacamole."]),
            new("Dad's chili", "Dinner", 150, 8,
                "Slow cooked and a little too spicy, as intended.",
                ["800 g ground beef", "2 cans kidney beans", "1 can crushed tomatoes", "1 onion", "3 tbsp chili powder", "1 tbsp cumin", "1 cup beef stock"],
                ["Brown the beef with the onion.", "Stir in the spices, tomatoes, beans and stock.", "Simmer on low for 2 hours, stirring from time to time."],
                IsPublic: false),
            new("Homemade granola", "Breakfast", 45, 10,
                "Crunchy clusters with a hint of maple.",
                ["3 cups rolled oats", "1 cup mixed nuts", "1/3 cup maple syrup", "1/4 cup coconut oil", "1 tsp cinnamon", "Dried fruit"],
                ["Mix the oats, nuts, syrup, oil and cinnamon.", "Spread on a tray and bake at 160°C for 30 minutes, stirring once.", "Cool completely before adding the dried fruit."],
                IsPublic: false),
        ]),
    ];
}
