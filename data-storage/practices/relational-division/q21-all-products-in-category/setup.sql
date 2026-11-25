-- Q21 setup: Customers who purchased ALL products in a category
IF DB_ID(N'Practice') IS NULL EXEC(N'CREATE DATABASE Practice');
GO
USE Practice;
GO
DROP TABLE IF EXISTS dbo.Purchases;
DROP TABLE IF EXISTS dbo.Products;
GO
CREATE TABLE dbo.Products (
    ProductId   int          NOT NULL PRIMARY KEY,
    ProductName nvarchar(50) NOT NULL,
    CategoryId  int          NOT NULL
);
CREATE TABLE dbo.Purchases (
    PurchaseId int NOT NULL PRIMARY KEY,
    CustomerId int NOT NULL,
    ProductId  int NOT NULL
);
INSERT INTO dbo.Products (ProductId, ProductName, CategoryId) VALUES
(1, N'Coffee', 1), (2, N'Tea', 1), (3, N'Juice', 1),
(4, N'Bread', 2);
INSERT INTO dbo.Purchases (PurchaseId, CustomerId, ProductId) VALUES
(1, 1, 1), (2, 1, 2), (3, 1, 3), (4, 1, 4),   -- customer 1: all of category 1
(5, 2, 1), (6, 2, 2), (7, 2, 1),              -- customer 2: missing Juice
(8, 3, 3), (9, 3, 2), (10, 3, 1), (11, 3, 2); -- customer 3: all of category 1, with duplicates
GO
