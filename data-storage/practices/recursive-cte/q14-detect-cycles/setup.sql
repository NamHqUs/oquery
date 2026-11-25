-- Q14 setup: Detect circular references in an employee hierarchy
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
(1, NULL),  -- top manager, no cycle
(2, 1),     -- valid chain
(3, 4),     -- cycle: 3 -> 4 -> 5 -> 3
(4, 5),
(5, 3),
(6, 6),     -- self-reference
(7, 2);     -- valid chain
GO
