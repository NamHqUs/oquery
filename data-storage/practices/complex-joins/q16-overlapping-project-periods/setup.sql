-- Q16 setup: Overlapping employee project periods
IF DB_ID(N'Practice') IS NULL EXEC(N'CREATE DATABASE Practice');
GO
USE Practice;
GO
DROP TABLE IF EXISTS dbo.ProjectAssignments;
GO
CREATE TABLE dbo.ProjectAssignments (
    AssignmentId int  NOT NULL PRIMARY KEY,
    EmployeeId   int  NOT NULL,
    ProjectId    int  NOT NULL,
    StartDate    date NOT NULL,
    EndDate      date NULL  -- NULL = still assigned
);
INSERT INTO dbo.ProjectAssignments (AssignmentId, EmployeeId, ProjectId, StartDate, EndDate) VALUES
(1, 1, 101, '2024-01-01', '2024-03-31'),
(2, 1, 102, '2024-03-01', '2024-06-30'),
(3, 1, 103, '2024-07-01', '2024-08-31'),
(4, 2, 101, '2024-02-01', '2024-02-28'),
(5, 2, 104, '2024-02-28', '2024-04-30'),
(6, 3, 105, '2024-01-01', NULL),
(7, 3, 106, '2024-06-01', '2024-09-30');
GO
