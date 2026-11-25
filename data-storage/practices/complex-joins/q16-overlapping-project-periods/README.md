# Q16 - Overlapping employee project periods

**Section:** Complex Joins · **Difficulty:** Hard · **Schema:** `dbo` · **Setup:** [setup.sql](./setup.sql)

## Problem

Find pairs of project assignments for the same employee whose date ranges overlap. Return the overlap start and end.

## Rules and assumptions

- Ranges are inclusive. Sharing a single day (for example 2024-02-28) counts as an overlap.
- `EndDate IS NULL` means the assignment is still open. Treat it as `9999-12-31`.
- Each pair is returned once (`AssignmentId` of the first is less than the second).

## Concept

Self-join on the same employee and require `a.Start <= b.End AND b.Start <= a.End`. This is the standard interval-overlap test. The overlap is `[MAX(starts), MIN(ends)]`.

## Example

| EmployeeId | FirstAssignmentId | SecondAssignmentId | OverlapStart | OverlapEnd |
|-----------:|------------------:|-------------------:|--------------|------------|
| 1          | 1                 | 2                  | 2024-03-01   | 2024-03-31 |
| 2          | 4                 | 5                  | 2024-02-28   | 2024-02-28 |
| 3          | 6                 | 7                  | 2024-06-01   | 2024-09-30 |

Employee 1's assignments 2 and 3 do not overlap.

## Reference solution

```sql
USE Practice;
WITH Normalized AS (
    SELECT AssignmentId, EmployeeId, ProjectId, StartDate,
           COALESCE(EndDate, '9999-12-31') AS EndDate
    FROM dbo.ProjectAssignments
)
SELECT a.EmployeeId,
       a.AssignmentId AS FirstAssignmentId,
       b.AssignmentId AS SecondAssignmentId,
       CASE WHEN a.StartDate > b.StartDate THEN a.StartDate ELSE b.StartDate END AS OverlapStart,
       CASE WHEN a.EndDate   < b.EndDate   THEN a.EndDate   ELSE b.EndDate   END AS OverlapEnd
FROM Normalized a
JOIN Normalized b
  ON b.EmployeeId = a.EmployeeId
 AND b.AssignmentId > a.AssignmentId
WHERE a.StartDate <= b.EndDate
  AND b.StartDate <= a.EndDate
ORDER BY a.EmployeeId, a.AssignmentId, b.AssignmentId;
```

## How to run

1. Run `setup.sql`.
2. Write your query against `dbo.ProjectAssignments`, then compare with the example above.
