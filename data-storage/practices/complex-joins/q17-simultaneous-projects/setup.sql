-- Q17 setup: Employees working on multiple projects simultaneously
IF DB_ID(N'Practice') IS NULL EXEC(N'CREATE DATABASE Practice');
GO
USE Practice;
GO
DROP TABLE IF EXISTS dbo.Assignments;
GO
CREATE TABLE dbo.Assignments (
    AssignmentId int  NOT NULL PRIMARY KEY,
    EmployeeId   int  NOT NULL,
    ProjectId    int  NOT NULL,
    StartDate    date NOT NULL,
    EndDate      date NULL  -- NULL = still assigned
);
INSERT INTO dbo.Assignments (AssignmentId, EmployeeId, ProjectId, StartDate, EndDate) VALUES
(1, 1, 201, '2024-01-01', '2024-01-31'),
(2, 1, 202, '2024-01-15', '2024-02-28'),
(3, 1, 203, '2024-02-10', '2024-02-20'),
(4, 2, 201, '2024-01-01', '2024-01-10'),
(5, 2, 202, '2024-01-11', '2024-01-20'),
(6, 3, 204, '2024-03-01', NULL),   -- same project twice, overlapping
(7, 3, 204, '2024-03-05', '2024-03-10');
GO
