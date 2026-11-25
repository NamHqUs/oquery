-- Q19 setup: Products never purchased together
IF DB_ID(N'Practice') IS NULL EXEC(N'CREATE DATABASE Practice');
GO
USE Practice;
GO
DROP TABLE IF EXISTS dbo.OrderLines;
GO
CREATE TABLE dbo.OrderLines (
    OrderId   int NOT NULL,
    ProductId int NOT NULL
);
INSERT INTO dbo.OrderLines (OrderId, ProductId) VALUES
(1, 1), (1, 2),
(2, 1), (2, 3),
(3, 2),
(4, 1), (4, 1);  -- duplicate line for the same product in one order
GO
