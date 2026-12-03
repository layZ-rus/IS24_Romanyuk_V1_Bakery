using BakeryApi.Models;
using Microsoft.EntityFrameworkCore;

namespace BakeryApi.Data
{
    public class BakeryDbContext : DbContext
    {
        public BakeryDbContext(DbContextOptions<BakeryDbContext> options) : base(options) { }

        public DbSet<User> Users => Set<User>();
        public DbSet<Product> Products => Set<Product>();
        public DbSet<RawMaterial> RawMaterials => Set<RawMaterial>();
        public DbSet<Recipe> Recipes => Set<Recipe>();
        public DbSet<Order> Orders => Set<Order>();
        public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    }

    public static class DataSeeder
    {
        public const int Seed = 240116;

        public static void Initialize(BakeryDbContext db)
        {
            db.Database.EnsureCreated();
            if (db.Products.Any()) return;

            var rng = new Random(Seed);

            var admin = new User { Login = "admin", PasswordHash = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes("admin123")), Role = "admin" };
            var oper = new User { Login = "operator", PasswordHash = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes("oper123")), Role = "operator" };
            db.Users.AddRange(admin, oper);
            db.SaveChanges();

            var materials = new List<RawMaterial>
            {
                new() { Code = "RAW-01", Unit = "кг", CurrentStock = 1200.0 },
                new() { Code = "RAW-02", Unit = "кг", CurrentStock = 95.0 },
                new() { Code = "RAW-03", Unit = "л",  CurrentStock = 250.0 },
                new() { Code = "RAW-04", Unit = "кг", CurrentStock = 60.0 }
            };
            db.RawMaterials.AddRange(materials);
            db.SaveChanges();

            string[] categories = { "Хлеб формовой", "Батон", "Сдоба", "Мелкоштучка" };
            var products = new List<Product>();
            for (int i = 1; i <= 6; i++)
            {
                products.Add(new Product
                {
                    Code = $"PRD-{i:D3}",
                    Category = categories[rng.Next(categories.Length)],
                    ShelfLifeHours = rng.Next(24, 73),
                    TrayCapacity = rng.Next(12, 24)
                });
            }
            db.Products.AddRange(products);
            db.SaveChanges();

            foreach (var p in products)
            {
                foreach (var m in materials)
                {
                    db.Recipes.Add(new Recipe
                    {
                        ProductId = p.Id,
                        MaterialId = m.Id,
                        AmountPerUnit = Math.Round(0.015 + rng.NextDouble() * 0.30, 3)
                    });
                }
            }
            db.SaveChanges();

            var today = DateTime.Today;
            for (int s = 1; s <= 5; s++)
            {
                var order = new Order
                {
                    ShopCode = $"SHOP-{s:D2}",
                    TargetDate = today,
                    Status = "new",
                    CreatedBy = oper.Id,
                    Items = new List<OrderItem>()
                };

                foreach (var p in products.OrderBy(_ => rng.Next()).Take(3))
                {
                    order.Items.Add(new OrderItem
                    {
                        ProductId = p.Id,
                        QtyOrdered = rng.Next(25, 95)
                    });
                }
                db.Orders.Add(order);
            }
            db.SaveChanges();
        }
    }
}
