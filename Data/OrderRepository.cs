using System.Data;
using CustomAdoService.Models;
using Microsoft.Data.SqlClient;

namespace CustomAdoService.Data;

public class OrderRepository
{
    private readonly string _connectionString;

    public OrderRepository(IConfiguration configuration)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");
    }

    // 1. Connected read by ID using SqlCommand + parameterized query
    public OrderDto? GetOrderById(int orderId)
    {
        using var connection = new SqlConnection(_connectionString);
        using var command = new SqlCommand(
            "SELECT OrderId, CustomerName, TotalAmount, CreatedAt FROM Orders WHERE OrderId = @OrderId",
            connection);

        command.Parameters.Add("@OrderId", SqlDbType.Int).Value = orderId;

        connection.Open();
        using var reader = command.ExecuteReader();
        if (!reader.Read())
        {
            return null;
        }

        return new OrderDto
        {
            OrderId = reader.GetInt32(0),
            CustomerName = reader.GetString(1),
            TotalAmount = reader.GetDecimal(2),
            CreatedAt = reader.GetDateTime(3)
        };
    }

    // 2. Disconnected retrieval using SqlDataAdapter and DataSet for read-heavy summary
    public DataSet GetOrdersSummaryDataSet()
    {
        using var connection = new SqlConnection(_connectionString);
        const string sql = @"
            SELECT OrderId, CustomerName, TotalAmount, CreatedAt FROM Orders;
            SELECT OrderItemId, OrderId, ProductName, Quantity, UnitPrice FROM OrderItems;";

        using var adapter = new SqlDataAdapter(sql, connection);
        var dataSet = new DataSet("OrdersSummary");

        // Fills DataSet in memory and closes connection automatically
        adapter.Fill(dataSet);
        return dataSet;
    }

    // 3. Multi-table insert using SqlTransaction with commit and rollback
    public int CreateOrderWithItems(CreateOrderRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.CustomerName))
        {
            throw new ArgumentException("Customer name is required.");
        }

        if (request.Items.Count == 0)
        {
            throw new ArgumentException("Order must contain at least one item.");
        }

        decimal totalAmount = request.Items.Sum(i => i.Quantity * i.UnitPrice);

        using var connection = new SqlConnection(_connectionString);
        connection.Open();

        using var transaction = connection.BeginTransaction();
        try
        {
            int newOrderId;
            using (var orderCmd = new SqlCommand(@"
                INSERT INTO Orders (CustomerName, TotalAmount)
                VALUES (@CustomerName, @TotalAmount);
                SELECT CAST(SCOPE_IDENTITY() AS INT);", connection, transaction))
            {
                orderCmd.Parameters.Add("@CustomerName", SqlDbType.NVarChar, 100).Value = request.CustomerName;
                orderCmd.Parameters.Add("@TotalAmount", SqlDbType.Decimal).Value = totalAmount;
                newOrderId = (int)orderCmd.ExecuteScalar()!;
            }

            foreach (var item in request.Items)
            {
                if (string.IsNullOrWhiteSpace(item.ProductName) || item.Quantity <= 0 || item.UnitPrice < 0)
                {
                    throw new InvalidOperationException("Invalid item details: product name, positive quantity, and non-negative price are required.");
                }

                using var itemCmd = new SqlCommand(@"
                    INSERT INTO OrderItems (OrderId, ProductName, Quantity, UnitPrice)
                    VALUES (@OrderId, @ProductName, @Quantity, @UnitPrice);", connection, transaction);

                itemCmd.Parameters.Add("@OrderId", SqlDbType.Int).Value = newOrderId;
                itemCmd.Parameters.Add("@ProductName", SqlDbType.NVarChar, 100).Value = item.ProductName;
                itemCmd.Parameters.Add("@Quantity", SqlDbType.Int).Value = item.Quantity;
                itemCmd.Parameters.Add("@UnitPrice", SqlDbType.Decimal).Value = item.UnitPrice;
                itemCmd.ExecuteNonQuery();
            }

            transaction.Commit();
            return newOrderId;
        }
        catch
        {
            transaction.Rollback();
            throw;
        }
    }

    // 4. Connected update using SqlCommand + parameters
    public bool UpdateCustomerName(int orderId, string customerName)
    {
        using var connection = new SqlConnection(_connectionString);
        using var command = new SqlCommand(
            "UPDATE Orders SET CustomerName = @CustomerName WHERE OrderId = @OrderId",
            connection);

        command.Parameters.Add("@CustomerName", SqlDbType.NVarChar, 100).Value = customerName;
        command.Parameters.Add("@OrderId", SqlDbType.Int).Value = orderId;

        connection.Open();
        return command.ExecuteNonQuery() > 0;
    }

    // 5. Connected delete using SqlCommand + parameters
    public bool DeleteOrder(int orderId)
    {
        using var connection = new SqlConnection(_connectionString);
        using var command = new SqlCommand(
            "DELETE FROM Orders WHERE OrderId = @OrderId",
            connection);

        command.Parameters.Add("@OrderId", SqlDbType.Int).Value = orderId;

        connection.Open();
        return command.ExecuteNonQuery() > 0;
    }
}
