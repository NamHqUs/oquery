-- Q15 setup: All paths between two nodes in a directed graph
IF DB_ID(N'Practice') IS NULL EXEC(N'CREATE DATABASE Practice');
GO
USE Practice;
GO
DROP TABLE IF EXISTS dbo.Edges;
GO
CREATE TABLE dbo.Edges (
    FromNode varchar(10) NOT NULL,
    ToNode   varchar(10) NOT NULL
);
INSERT INTO dbo.Edges (FromNode, ToNode) VALUES
('A', 'B'), ('A', 'C'),
('B', 'D'),
('C', 'D'), ('C', 'E'),
('D', 'E'),
('E', 'B');  -- cycle: B -> D -> E -> B
GO
