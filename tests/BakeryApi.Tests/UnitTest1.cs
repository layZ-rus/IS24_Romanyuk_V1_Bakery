using BakeryApi.Models;
using BakeryApi.Services;
using Xunit;

namespace BakeryApi.Tests
{
    public class ProductionPlannerTests
    {
        private readonly ProductionPlannerService _service = new();

        [Fact]
        public void CalculateShiftPlan_ValidOrders_CalculatesTasksTraysAndMaterials()
        {
            var date = new DateTime(2026, 12, 2);
            var products = new List<Product> { new() { Id = 1, Code = "PRD-001", TrayCapacity = 20 } };
            var materials = new List<RawMaterial> { new() { Id = 1, Code = "RAW-01", Unit = "кг", CurrentStock = 500 } };
            var recipes = new List<Recipe> { new() { Id = 1, ProductId = 1, MaterialId = 1, AmountPerUnit = 0.5 } };
            var orders = new List<Order>
            {
                new() { Id = 1, ShopCode = "SHOP-01", TargetDate = date, Status = "new", Items = new() { new() { ProductId = 1, QtyOrdered = 100 } } }
            };

            var res = _service.CalculateShiftPlan(date, orders, products, recipes, materials, 1.05);

            Assert.True(res.CanStartShift);
            Assert.Equal(240116, res.SeedUsed);
            Assert.Single(res.Tasks);
            Assert.Equal(105, res.Tasks[0].PlannedQty);
            Assert.Equal(6, res.Tasks[0].TraysRequired);
            Assert.Equal(52.5, res.Materials[0].RequiredQty);
            Assert.Equal(0, res.Materials[0].DeficitQty);
        }

        [Fact]
        public void CalculateShiftPlan_MaterialDeficit_BlocksShiftStart()
        {
            var date = DateTime.Today;
            var products = new List<Product> { new() { Id = 1, Code = "PRD-001", TrayCapacity = 10 } };
            var materials = new List<RawMaterial> { new() { Id = 1, Code = "RAW-01", Unit = "кг", CurrentStock = 10 } };
            var recipes = new List<Recipe> { new() { Id = 1, ProductId = 1, MaterialId = 1, AmountPerUnit = 0.5 } };
            var orders = new List<Order>
            {
                new() { TargetDate = date, Status = "new", Items = new() { new() { ProductId = 1, QtyOrdered = 40 } } }
            };

            var res = _service.CalculateShiftPlan(date, orders, products, recipes, materials, 1.0);

            Assert.False(res.CanStartShift);
            Assert.Equal(10, res.Materials[0].DeficitQty);
        }

        [Fact]
        public void CalculateShiftPlan_NoOrdersOnDate_ReturnsEmptyAndFalse()
        {
            var res = _service.CalculateShiftPlan(DateTime.Today, new List<Order>(), new List<Product>(), new List<Recipe>(), new List<RawMaterial>());
            Assert.False(res.CanStartShift);
            Assert.Empty(res.Tasks);
        }

        [Fact]
        public void CalculateShiftPlan_NegativeQuantity_ThrowsArgumentException()
        {
            var date = DateTime.Today;
            var products = new List<Product> { new() { Id = 1, Code = "PRD-001", TrayCapacity = 10 } };
            var orders = new List<Order> { new() { TargetDate = date, Status = "new", Items = new() { new() { ProductId = 1, QtyOrdered = -5 } } } };

            Assert.Throws<ArgumentException>(() => _service.CalculateShiftPlan(date, orders, products, new List<Recipe>(), new List<RawMaterial>()));
        }

        [Fact]
        public void CalculateShiftPlan_ZeroTrayCapacity_ThrowsInvalidOperationException()
        {
            var date = DateTime.Today;
            var products = new List<Product> { new() { Id = 1, Code = "PRD-001", TrayCapacity = 0 } };
            var orders = new List<Order> { new() { TargetDate = date, Status = "new", Items = new() { new() { ProductId = 1, QtyOrdered = 10 } } } };

            Assert.Throws<InvalidOperationException>(() => _service.CalculateShiftPlan(date, orders, products, new List<Recipe>(), new List<RawMaterial>()));
        }

        [Fact]
        public void CalculateShiftPlan_MissingRecipe_ThrowsInvalidOperationException()
        {
            var date = DateTime.Today;
            var products = new List<Product> { new() { Id = 1, Code = "PRD-001", TrayCapacity = 10 } };
            var orders = new List<Order> { new() { TargetDate = date, Status = "new", Items = new() { new() { ProductId = 1, QtyOrdered = 10 } } } };

            Assert.Throws<InvalidOperationException>(() => _service.CalculateShiftPlan(date, orders, products, new List<Recipe>(), new List<RawMaterial>()));
        }

        [Fact]
        public void CalculateShiftPlan_InvalidReserveFactor_ThrowsArgumentException()
        {
            Assert.Throws<ArgumentException>(() => _service.CalculateShiftPlan(DateTime.Today, new List<Order>(), new List<Product>(), new List<Recipe>(), new List<RawMaterial>(), 0.9));
        }

        [Fact]
        public void CalculateShiftPlan_IgnoresAlreadyShippedOrders()
        {
            var date = DateTime.Today;
            var products = new List<Product> { new() { Id = 1, Code = "PRD-001", TrayCapacity = 10 } };
            var orders = new List<Order> { new() { TargetDate = date, Status = "shipped", Items = new() { new() { ProductId = 1, QtyOrdered = 50 } } } };

            var res = _service.CalculateShiftPlan(date, orders, products, new List<Recipe>(), new List<RawMaterial>());
            Assert.Empty(res.Tasks);
        }
    }
}
