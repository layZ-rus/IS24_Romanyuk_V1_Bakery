using BakeryApi.Data;
using BakeryApi.Models;
using BakeryApi.Services;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BakeryApi.Controllers
{
    public record LoginRequest(string Login, string Password);
    public record CreateOrderItemDto(int ProductId, int QtyOrdered);
    public record CreateOrderRequest(string ShopCode, DateTime TargetDate, int CreatedBy, List<CreateOrderItemDto> Items);
    public record ShipmentUpdateDto(int OrderItemId, int QtyShipped);
    public record ReturnUpdateDto(int OrderItemId, int QtyReturned);

    [ApiController]
    [Route("api")]
    public class BakeryController : ControllerBase
    {
        private readonly BakeryDbContext _db;
        private readonly ProductionPlannerService _planner;

        public BakeryController(BakeryDbContext db, ProductionPlannerService planner)
        {
            _db = db;
            _planner = planner;
        }

        [HttpPost("auth/login")]
        public async Task<IActionResult> Login([FromBody] LoginRequest req)
        {
            var hash = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(req.Password));
            var user = await _db.Users.FirstOrDefaultAsync(u => u.Login == req.Login && u.PasswordHash == hash);
            if (user == null) return Unauthorized(new { message = "Неверный логин или пароль" });

            return Ok(new { user.Id, user.Login, user.Role, token = $"jwt-mock-{user.Id}-{user.Role}" });
        }

        [HttpGet("products")]
        public async Task<IActionResult> GetProducts() => Ok(await _db.Products.ToListAsync());

        [HttpGet("materials/stock")]
        public async Task<IActionResult> GetMaterials() => Ok(await _db.RawMaterials.ToListAsync());

        [HttpGet("orders")]
        public async Task<IActionResult> GetOrders([FromQuery] DateTime? date, [FromQuery] string? status)
        {
            var query = _db.Orders.Include(o => o.Items).ThenInclude(i => i.Product).AsQueryable();
            if (date.HasValue) query = query.Where(o => o.TargetDate.Date == date.Value.Date);
            if (!string.IsNullOrEmpty(status)) query = query.Where(o => o.Status == status);
            return Ok(await query.ToListAsync());
        }

        [HttpPost("orders")]
        public async Task<IActionResult> CreateOrder([FromBody] CreateOrderRequest req)
        {
            if (req.Items == null || !req.Items.Any())
                return BadRequest(new { message = "Заявка не может быть пустой" });

            var order = new Order
            {
                ShopCode = req.ShopCode,
                TargetDate = req.TargetDate.Date,
                Status = "new",
                CreatedBy = req.CreatedBy,
                Items = req.Items.Select(i => new OrderItem
                {
                    ProductId = i.ProductId,
                    QtyOrdered = i.QtyOrdered
                }).ToList()
            };

            _db.Orders.Add(order);
            await _db.SaveChangesAsync();
            return Ok(order);
        }

        [HttpPatch("orders/{id}/shipment")]
        public async Task<IActionResult> ConfirmShipment(int id, [FromBody] List<ShipmentUpdateDto> updates)
        {
            var order = await _db.Orders.Include(o => o.Items).FirstOrDefaultAsync(o => o.Id == id);
            if (order == null) return NotFound();

            foreach (var upd in updates)
            {
                var item = order.Items.FirstOrDefault(i => i.Id == upd.OrderItemId);
                if (item != null) item.QtyShipped = upd.QtyShipped;
            }
            order.Status = "shipped";
            await _db.SaveChangesAsync();
            return Ok(order);
        }

        [HttpPatch("orders/{id}/return")]
        public async Task<IActionResult> ConfirmReturn(int id, [FromBody] List<ReturnUpdateDto> updates)
        {
            var order = await _db.Orders.Include(o => o.Items).FirstOrDefaultAsync(o => o.Id == id);
            if (order == null) return NotFound();

            foreach (var upd in updates)
            {
                var item = order.Items.FirstOrDefault(i => i.Id == upd.OrderItemId);
                if (item != null)
                {
                    if (upd.QtyReturned > item.QtyShipped)
                        return BadRequest(new { message = "Возврат не может превышать отгруженное количество" });
                    item.QtyReturned = upd.QtyReturned;
                }
            }
            order.Status = "returned";
            await _db.SaveChangesAsync();
            return Ok(order);
        }

        [HttpPost("production/calculate")]
        public async Task<IActionResult> CalculateProduction([FromQuery] DateTime? date, [FromQuery] double reserve = 1.05)
        {
            var target = (date ?? DateTime.Today).Date;
            var orders = await _db.Orders.Include(o => o.Items).ToListAsync();
            var products = await _db.Products.ToListAsync();
            var recipes = await _db.Recipes.ToListAsync();
            var materials = await _db.RawMaterials.ToListAsync();

            try
            {
                var result = _planner.CalculateShiftPlan(target, orders, products, recipes, materials, reserve);
                return Ok(result);
            }
            catch (Exception ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }

        [HttpGet("reports/summary.xlsx")]
        public async Task<IActionResult> ExportSummaryExcel([FromQuery] DateTime? date)
        {
            var target = (date ?? DateTime.Today).Date;
            var orders = await _db.Orders
                .Include(o => o.Items)
                .ThenInclude(i => i.Product)
                .Where(o => o.TargetDate.Date == target)
                .ToListAsync();

            using var workbook = new XLWorkbook();
            var ws = workbook.Worksheets.Add("Сводка смены");

            ws.Cell(1, 1).Value = $"Сводный отчёт хлебокомбината за {target:dd.MM.yyyy} (Seed: {DataSeeder.Seed})";
            ws.Range(1, 1, 1, 6).Merge().Style.Font.SetBold().Font.SetFontSize(13);

            string[] headers = { "Точка", "Код изделия", "Категория", "Заказано (шт.)", "Отгружено (шт.)", "Возврат (шт.)" };
            for (int c = 0; c < headers.Length; c++)
            {
                ws.Cell(3, c + 1).Value = headers[c];
                ws.Cell(3, c + 1).Style.Font.SetBold().Fill.SetBackgroundColor(XLColor.LightGray);
            }

            int row = 4;
            foreach (var ord in orders)
            {
                foreach (var item in ord.Items)
                {
                    ws.Cell(row, 1).Value = ord.ShopCode;
                    ws.Cell(row, 2).Value = item.Product?.Code ?? $"ID-{item.ProductId}";
                    ws.Cell(row, 3).Value = item.Product?.Category ?? "";
                    ws.Cell(row, 4).Value = item.QtyOrdered;
                    ws.Cell(row, 5).Value = item.QtyShipped;
                    ws.Cell(row, 6).Value = item.QtyReturned;
                    row++;
                }
            }
            ws.Columns().AdjustToContents();

            using var stream = new MemoryStream();
            workbook.SaveAs(stream);
            return File(
                stream.ToArray(),
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                $"Bakery_Summary_{target:yyyy-MM-dd}.xlsx"
            );
        }
    }
}
