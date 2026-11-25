-- Q18 setup: Same product purchased more than once within 30 days
IF DB_ID(N'Practice') IS NULL EXEC(N'CREATE DATABASE Practice');
GO
USE Practice;
GO
DROP TABLE IF EXISTS dbo.Orders;
GO
CREATE TABLE dbo.Orders (
    OrderId    int  NOT NULL PRIMARY KEY,
    CustomerId int  NOT NULL,
    ProductId  int  NOT NULL,
    OrderDate  date NOT NULL,
    Quantity   int  NOT NULL
);
INSERT INTO dbo.Orders (OrderId, CustomerId, ProductId, OrderDate, Quantity) VALUES
(1, 1, 1, '2024-01-01', 2),
(2, 1, 1, '2024-01-20', 1),   -- 19 days after order 1: qualifies
(3, 1, 1, '2024-03-01', 1),   -- 41+ days after order 2: no
(4, 1, 2, '2024-01-05', 3),   -- different product
(5, 2, 1, '2024-01-01', 1),
(6, 2, 1, '2024-02-15', 1),   -- 45 days: no
(7, 3, 1, '2024-01-01', 1),
(8, 3, 1, '2024-01-01', 2);   -- same day: 0 days apart, qualifies
GO
