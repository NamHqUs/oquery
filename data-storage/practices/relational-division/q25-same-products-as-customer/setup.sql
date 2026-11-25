-- Q25 setup: Customers who purchased every product a specific customer purchased
IF DB_ID(N'Practice') IS NULL EXEC(N'CREATE DATABASE Practice');
GO
USE Practice;
GO
DROP TABLE IF EXISTS dbo.Purchases;
GO
CREATE TABLE dbo.Purchases (
    PurchaseId int NOT NULL PRIMARY KEY,
    CustomerId int NOT NULL,
    ProductId  int NOT NULL
);
INSERT INTO dbo.Purchases (PurchaseId, CustomerId, ProductId) VALUES
(1, 1, 1), (2, 1, 2), (3, 1, 3),              -- reference customer: products 1, 2, 3
(4, 2, 1), (5, 2, 2), (6, 2, 3), (7, 2, 4),   -- superset: qualifies
(8, 3, 1), (9, 3, 2),                         -- missing product 3
(10, 4, 1), (11, 4, 2), (12, 4, 3), (13, 4, 3), -- exact match with duplicate: qualifies
(14, 5, 4);                                   -- no overlap
GO
