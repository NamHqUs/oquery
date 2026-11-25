-- Q06 setup: Top 3 highest-paid employees per department, including ties
IF DB_ID(N'Practice') IS NULL EXEC(N'CREATE DATABASE Practice');
GO
USE Practice;
GO
DROP TABLE IF EXISTS dbo.Employees;
GO
CREATE TABLE dbo.Employees (
    EmployeeId   int           NOT NULL,
    FullName     nvarchar(100) NOT NULL,
    DepartmentId int           NOT NULL,
    Salary       decimal(10, 2) NULL
);
INSERT INTO dbo.Employees (EmployeeId, FullName, DepartmentId, Salary) VALUES
(1, N'Alice', 1, 9000), (2, N'Bob', 1, 8000), (3, N'Carol', 1, 8000),
(4, N'Dan', 1, 7000), (5, N'Eve', 1, 6000),
(6, N'Frank', 2, 5000), (7, N'Grace', 2, 4000), (8, N'Heidi', 2, NULL);
GO
