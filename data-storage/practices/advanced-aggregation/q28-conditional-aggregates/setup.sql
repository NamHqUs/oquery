-- Q28 setup: Multiple conditional aggregates in one query
IF DB_ID(N'Practice') IS NULL EXEC(N'CREATE DATABASE Practice');
GO
USE Practice;
GO
DROP TABLE IF EXISTS dbo.Orders;
GO
CREATE TABLE dbo.Orders (
    OrderId     int            NOT NULL PRIMARY KEY,
    CustomerId  int            NOT NULL,
    OrderStatus varchar(20)    NOT NULL,
    Amount      decimal(10, 2) NULL,   -- NULL = amount not yet priced
    OrderDate   date           NOT NULL
);
INSERT INTO dbo.Orders (OrderId, CustomerId, OrderStatus, Amount, OrderDate) VALUES
(1, 1, 'Completed', 600, '2024-01-05'),
(2, 1, 'Completed', 200, '2024-02-05'),
(3, 1, 'Cancelled', 900, '2024-02-10'),
(4, 1, 'Pending',   NULL, '2024-03-01'),
(5, 2, 'Completed', 450, '2024-01-20'),
(6, 2, 'Cancelled',  50, '2024-01-25'),
(7, 3, 'Pending',   700, '2024-02-14');
GO
