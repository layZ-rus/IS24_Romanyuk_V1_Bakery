using BakeryApi.Data;
using BakeryApi.Models;

namespace BakeryApi.Services
{
    public record ProductionTaskDto(string ProductCode, int OrderedQty, int PlannedQty, int TraysRequired);
    public record MaterialNeedDto(string MaterialCode, string Unit, double RequiredQty, double InStockQty, double DeficitQty);
    public record ProductionPlanResult(
        string Date,
        int SeedUsed,
        bool CanStartShift,
        List<ProductionTaskDto> Tasks,
        List<MaterialNeedDto> Materials
    );

    public class ProductionPlannerService
    {
        public ProductionPlanResult CalculateShiftPlan(
            DateTime targetDate,
            IEnumerable<Order> orders,
            IEnumerable<Product> products,
            IEnumerable<Recipe> recipes,
            IEnumerable<RawMaterial> materials,
            double reserveFactor = 1.05)
        {
            if (reserveFactor < 1.0)
                throw new ArgumentException("Коэффициент страхового запаса не может быть меньше 1.0");

            var dateOrders = orders
                .Where(o => o.TargetDate.Date == targetDate.Date && o.Status == "new")
                .ToList();

            var productMap = products.ToDictionary(p => p.Id);
            var recipeList = recipes.ToList();
            var materialMap = materials.ToDictionary(m => m.Id);

            var tasks = new List<ProductionTaskDto>();
            var plannedByProduct = new Dictionary<int, int>();

            foreach (var group in dateOrders.SelectMany(o => o.Items).GroupBy(i => i.ProductId))
            {
                if (!productMap.TryGetValue(group.Key, out var product))
                    throw new InvalidOperationException($"Изделие ID={group.Key} не найдено.");

                if (product.TrayCapacity <= 0)
                    throw new InvalidOperationException($"Некорректная вместимость лотка у {product.Code}.");

                int totalOrdered = group.Sum(x => x.QtyOrdered);
                if (totalOrdered < 0)
                    throw new ArgumentException($"Отрицательное количество в заявке для {product.Code}.");

                if (totalOrdered == 0) continue;

                int plannedQty = (int)Math.Ceiling(totalOrdered * reserveFactor);
                int trays = (int)Math.Ceiling((double)plannedQty / product.TrayCapacity);

                plannedByProduct[product.Id] = plannedQty;
                tasks.Add(new ProductionTaskDto(product.Code, totalOrdered, plannedQty, trays));
            }

            var materialNeeds = new Dictionary<int, double>();
            foreach (var (productId, plannedQty) in plannedByProduct)
            {
                var prodRecipes = recipeList.Where(r => r.ProductId == productId).ToList();
                if (!prodRecipes.Any())
                    throw new InvalidOperationException($"Отсутствует рецептура для изделия ID={productId}.");

                foreach (var rec in prodRecipes)
                {
                    if (!materialNeeds.ContainsKey(rec.MaterialId))
                        materialNeeds[rec.MaterialId] = 0;

                    materialNeeds[rec.MaterialId] += plannedQty * rec.AmountPerUnit;
                }
            }

            var materialReport = new List<MaterialNeedDto>();
            bool hasDeficit = false;

            foreach (var (matId, reqQty) in materialNeeds)
            {
                var mat = materialMap[matId];
                double roundedReq = Math.Round(reqQty, 3);
                double deficit = roundedReq > mat.CurrentStock ? Math.Round(roundedReq - mat.CurrentStock, 3) : 0;

                if (deficit > 0) hasDeficit = true;

                materialReport.Add(new MaterialNeedDto(mat.Code, mat.Unit, roundedReq, mat.CurrentStock, deficit));
            }

            return new ProductionPlanResult(
                targetDate.ToString("yyyy-MM-dd"),
                DataSeeder.Seed,
                !hasDeficit && tasks.Any(),
                tasks,
                materialReport
            );
        }
    }
}
