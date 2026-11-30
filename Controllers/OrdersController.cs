using System.Data;
using CustomAdoService.Data;
using CustomAdoService.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;

namespace CustomAdoService.Controllers;

[ApiController]
[Route("api/[controller]")]
public class OrdersController : ControllerBase
{
    private readonly OrderRepository _repository;
    private readonly IMemoryCache _cache;
    private readonly TimeSpan _cacheExpiration;

    public OrdersController(OrderRepository repository, IMemoryCache cache, IConfiguration configuration)
    {
        _repository = repository;
        _cache = cache;
        int seconds = configuration.GetValue<int?>("CacheSettings:ExpirationSeconds") ?? 30;
        _cacheExpiration = TimeSpan.FromSeconds(seconds);
    }

    // Endpoint 1: GET cached read-heavy summary built from disconnected DataSet
    [HttpGet("summary")]
    public IActionResult GetSummary()
    {
        const string cacheKey = "orders_summary_v1";

        if (_cache.TryGetValue(cacheKey, out List<object>? cachedSummary) && cachedSummary is not null)
        {
            return Ok(new { source = "cache", data = cachedSummary });
        }

        DataSet ds = _repository.GetOrdersSummaryDataSet();
        DataTable ordersTable = ds.Tables[0];
        DataTable itemsTable = ds.Tables[1];

        var result = ordersTable.AsEnumerable().Select(row => new
        {
            OrderId = row.Field<int>("OrderId"),
            CustomerName = row.Field<string>("CustomerName"),
            TotalAmount = row.Field<decimal>("TotalAmount"),
            CreatedAt = row.Field<DateTime>("CreatedAt"),
            Items = itemsTable.AsEnumerable()
                .Where(item => item.Field<int>("OrderId") == row.Field<int>("OrderId"))
                .Select(item => new
                {
                    OrderItemId = item.Field<int>("OrderItemId"),
                    ProductName = item.Field<string>("ProductName"),
                    Quantity = item.Field<int>("Quantity"),
                    UnitPrice = item.Field<decimal>("UnitPrice")
                }).ToList()
        }).Cast<object>().ToList();

        _cache.Set(cacheKey, result, new MemoryCacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = _cacheExpiration
        });

        return Ok(new { source = "database", data = result });
    }

    // Endpoint 2: GET single order by ID (cached per orderId)
    [HttpGet("{id:int}")]
    public IActionResult GetById(int id)
    {
        string cacheKey = $"order_{id}";
        if (_cache.TryGetValue(cacheKey, out OrderDto? order) && order is not null)
        {
            return Ok(order);
        }

        order = _repository.GetOrderById(id);
        if (order is null)
        {
            return NotFound();
        }

        _cache.Set(cacheKey, order, _cacheExpiration);
        return Ok(order);
    }

    // Endpoint 3: POST create order + items atomically via transaction
    [HttpPost]
    public IActionResult Create([FromBody] CreateOrderRequest request)
    {
        try
        {
            int id = _repository.CreateOrderWithItems(request);
            _cache.Remove("orders_summary_v1");
            return CreatedAtAction(nameof(GetById), new { id }, new { OrderId = id });
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    // Endpoint 4: PUT update customer name for an order
    [HttpPut("{id:int}")]
    public IActionResult UpdateCustomer(int id, [FromBody] UpdateCustomerRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.CustomerName))
        {
            return BadRequest(new { error = "Customer name is required." });
        }

        bool updated = _repository.UpdateCustomerName(id, request.CustomerName);
        if (!updated)
        {
            return NotFound();
        }

        _cache.Remove($"order_{id}");
        _cache.Remove("orders_summary_v1");
        return NoContent();
    }

    // Endpoint 5: DELETE order by ID
    [HttpDelete("{id:int}")]
    public IActionResult Delete(int id)
    {
        bool deleted = _repository.DeleteOrder(id);
        if (!deleted)
        {
            return NotFound();
        }

        _cache.Remove($"order_{id}");
        _cache.Remove("orders_summary_v1");
        return NoContent();
    }
}
