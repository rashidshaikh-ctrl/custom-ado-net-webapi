CREATE DATABASE CustomAdoServiceDb;
GO
USE CustomAdoServiceDb;
GO

CREATE TABLE Orders (
    OrderId INT IDENTITY(1,1) PRIMARY KEY,
    CustomerName NVARCHAR(100) NOT NULL,
    TotalAmount DECIMAL(18,2) NOT NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME()
);

CREATE TABLE OrderItems (
    OrderItemId INT IDENTITY(1,1) PRIMARY KEY,
    OrderId INT NOT NULL FOREIGN KEY REFERENCES Orders(OrderId) ON DELETE CASCADE,
    ProductName NVARCHAR(100) NOT NULL,
    Quantity INT NOT NULL,
    UnitPrice DECIMAL(18,2) NOT NULL
);
GO

INSERT INTO Orders (CustomerName, TotalAmount) VALUES ('Aarav Sharma', 1200.00);
INSERT INTO OrderItems (OrderId, ProductName, Quantity, UnitPrice) VALUES (1, 'Mechanical Keyboard', 1, 1200.00);
GO
