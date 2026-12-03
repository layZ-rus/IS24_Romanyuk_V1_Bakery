using System.ComponentModel.DataAnnotations;

namespace BakeryApi.Models
{
    public class User
    {
        public int Id { get; set; }
        [Required] public string Login { get; set; } = string.Empty;
        [Required] public string PasswordHash { get; set; } = string.Empty;
        [Required] public string Role { get; set; } = "operator";
    }

    public class Product
    {
        public int Id { get; set; }
        [Required] public string Code { get; set; } = string.Empty;
        [Required] public string Category { get; set; } = string.Empty;
        public int ShelfLifeHours { get; set; }
        public int TrayCapacity { get; set; }
    }

    public class RawMaterial
    {
        public int Id { get; set; }
        [Required] public string Code { get; set; } = string.Empty;
        [Required] public string Unit { get; set; } = "кг";
        public double CurrentStock { get; set; }
    }

    public class Recipe
    {
        public int Id { get; set; }
        public int ProductId { get; set; }
        public Product? Product { get; set; }
        public int MaterialId { get; set; }
        public RawMaterial? Material { get; set; }
        public double AmountPerUnit { get; set; }
    }

    public class Order
    {
        public int Id { get; set; }
        [Required] public string ShopCode { get; set; } = string.Empty;
        public DateTime TargetDate { get; set; }
        [Required] public string Status { get; set; } = "new";
        public int CreatedBy { get; set; }
        public List<OrderItem> Items { get; set; } = new();
    }

    public class OrderItem
    {
        public int Id { get; set; }
        public int OrderId { get; set; }
        public int ProductId { get; set; }
        public Product? Product { get; set; }
        public int QtyOrdered { get; set; }
        public int QtyShipped { get; set; }
        public int QtyReturned { get; set; }
    }
}
