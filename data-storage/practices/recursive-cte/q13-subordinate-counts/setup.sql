-- Q13 setup: Total subordinates for every manager (all levels)
IF DB_ID(N'Practice') IS NULL EXEC(N'CREATE DATABASE Practice');
GO
USE Practice;
GO
DROP TABLE IF EXISTS dbo.Employees;
GO
CREATE TABLE dbo.Employees (
    EmployeeId int NOT NULL PRIMARY KEY,
    ManagerId  int NULL
);
INSERT INTO dbo.Employees (EmployeeId, ManagerId) VALUES
(1, NULL), (2, 1), (3, 1), (4, 2), (5, 2),
(6, 4), (7, 4), (8, 3), (9, 8), (10, 9);
GO
