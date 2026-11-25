-- Q11 setup: Employees under a manager, all hierarchy levels
IF DB_ID(N'Practice') IS NULL EXEC(N'CREATE DATABASE Practice');
GO
USE Practice;
GO
DROP TABLE IF EXISTS dbo.Employees;
GO
CREATE TABLE dbo.Employees (
    EmployeeId int           NOT NULL PRIMARY KEY,
    FullName   nvarchar(100) NOT NULL,
    ManagerId  int           NULL
);
INSERT INTO dbo.Employees (EmployeeId, FullName, ManagerId) VALUES
(1, N'Ava Chen',   NULL),
(2, N'Ben Ortiz',  1),
(3, N'Cara Diaz',  1),
(4, N'Dev Patel',  2),
(5, N'Ella Kim',   4),
(6, N'Finn Walsh', 4),
(7, N'Gia Rossi',  3),
(8, N'Hugo Lee',   5);
GO
