# Q04 - Employees who worked at least 5 consecutive days

**Section:** Gaps and Islands · **Difficulty:** Hard · **Schema:** `dbo` · **Setup:** [setup.sql](./setup.sql)

## Problem

Return every employee streak of at least 5 consecutive worked days, with start date, end date, and length. This is the threshold variant of Q01.

## Rules and assumptions

- A day counts as worked when `Hours > 0`. NULL and 0 do not count.
- Duplicate log rows for the same day count once.

## Concept

Filter to worked days first, then apply the islands technique. The threshold goes in a final `WHERE`.

## Example

| EmployeeId | StartDate  | EndDate    | ConsecutiveDays |
|-----------:|------------|------------|----------------:|
| 1          | 2024-01-01 | 2024-01-05 | 5               |
| 3          | 2024-01-05 | 2024-01-09 | 5               |

Employee 2 (4 days) is excluded.

## Reference solution

```sql
USE Practice;
DECLARE @MinDays int = 5;

WITH WorkedDays AS (
    SELECT DISTINCT EmployeeId, WorkDate FROM dbo.DailyLogs WHERE Hours > 0
),
Islands AS (
    SELECT EmployeeId, WorkDate,
           DATEADD(DAY, -ROW_NUMBER() OVER (PARTITION BY EmployeeId ORDER BY WorkDate), WorkDate) AS IslandKey
    FROM WorkedDays
),
Streaks AS (
    SELECT EmployeeId, MIN(WorkDate) AS StartDate, MAX(WorkDate) AS EndDate, COUNT(*) AS ConsecutiveDays
    FROM Islands
    GROUP BY EmployeeId, IslandKey
)
SELECT EmployeeId, StartDate, EndDate, ConsecutiveDays
FROM Streaks
WHERE ConsecutiveDays >= @MinDays
ORDER BY EmployeeId, StartDate;
```

## How to run

1. Run `setup.sql`.
2. Write your query against `dbo.DailyLogs`, then compare with the example above.
