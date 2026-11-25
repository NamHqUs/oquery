# Q15 - All paths between two nodes in a directed graph

**Section:** Recursive CTE · **Difficulty:** Expert · **Schema:** `dbo` · **Setup:** [setup.sql](./setup.sql)

## Problem

List every simple path (no repeated node) from `@StartNode = 'A'` to `@TargetNode = 'E'`, with the number of hops.

## Rules and assumptions

- A path may not visit the same node twice. Cycles such as `B -> D -> E -> B` are cut off.
- Paths are returned as text, for example `A -> C -> E`.

## Concept

Carry the visited path in a delimited string. Extend a path along an outgoing edge only when the next node is not already in it. This is the same cycle guard as Q14, applied to path enumeration. The number of paths can grow exponentially, so add a hop limit on large graphs.

## Example

| PathText          | Hops |
|-------------------|-----:|
| A -> C -> E       | 2    |
| A -> B -> D -> E  | 3    |
| A -> C -> D -> E  | 3    |

## Reference solution

```sql
USE Practice;
DECLARE @StartNode varchar(10) = 'A';
DECLARE @TargetNode varchar(10) = 'E';

WITH Paths AS (
    SELECT e.ToNode AS CurrentNode,
           CAST(CONCAT(N'>', @StartNode, N'>', e.ToNode, N'>') AS varchar(MAX)) AS VisitedPath,
           1 AS Hops
    FROM dbo.Edges e
    WHERE e.FromNode = @StartNode
    UNION ALL
    SELECT e.ToNode,
           CAST(CONCAT(p.VisitedPath, e.ToNode, N'>') AS varchar(MAX)),
           p.Hops + 1
    FROM Paths p
    JOIN dbo.Edges e ON e.FromNode = p.CurrentNode
    WHERE CHARINDEX(CONCAT(N'>', e.ToNode, N'>'), p.VisitedPath) = 0
)
SELECT REPLACE(SUBSTRING(VisitedPath, 2, LEN(VisitedPath) - 2), N'>', N' -> ') AS PathText,
       Hops
FROM Paths
WHERE CurrentNode = @TargetNode
ORDER BY Hops, PathText;
```

## How to run

1. Run `setup.sql`.
2. Write your query against `dbo.Edges`, then compare with the example above.
