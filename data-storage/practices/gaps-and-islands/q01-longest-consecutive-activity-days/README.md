# Q01 - Longest consecutive activity days per employee

**Section:** Gaps and Islands · **Difficulty:** Hard · **Schema:** `dbo` · **Setup:** [setup.sql](./setup.sql)

## Problem

For each employee, find the longest run of consecutive activity days. Return the employee, the streak length, and the streak's start and end dates.

## Rules and assumptions

- Duplicate rows for the same employee and day count once.
- If an employee has several longest streaks, return the earliest one.

## Concept

Islands technique: for consecutive dates, `date - ROW_NUMBER()` is constant within a run. That constant identifies each island, so grouping by it gives one row per streak.

## Example

Setup data: employee 1 has a duplicate on 2024-01-03 and a gap on 2024-01-04.

| EmployeeId | LongestStreakDays | StartDate  | EndDate    |
|-----------:|------------------:|------------|------------|
| 1          | 4                 | 2024-01-05 | 2024-01-08 |
| 2          | 2                 | 2024-01-10 | 2024-01-11 |
| 3          | 1                 | 2024-01-01 | 2024-01-01 |

## Reference solution

```sql
USE Practice;
WITH DistinctDays AS (
    SELECT DISTINCT EmployeeId, ActivityDate FROM dbo.Activity
),
Islands AS (
    SELECT EmployeeId, ActivityDate,
           DATEADD(DAY, -ROW_NUMBER() OVER (PARTITION BY EmployeeId ORDER BY ActivityDate), ActivityDate) AS IslandKey
    FROM DistinctDays
),
Streaks AS (
    SELECT EmployeeId, MIN(ActivityDate) AS StartDate, MAX(ActivityDate) AS EndDate, COUNT(*) AS StreakDays
    FROM Islands
    GROUP BY EmployeeId, IslandKey
)
SELECT EmployeeId, StreakDays AS LongestStreakDays, StartDate, EndDate
FROM (
    SELECT *, ROW_NUMBER() OVER (PARTITION BY EmployeeId ORDER BY StreakDays DESC, StartDate) AS rn
    FROM Streaks
) s
WHERE rn = 1;
```

## How to run

1. Run `setup.sql`.
2. Write your query against `dbo.Activity`, then compare with the example above.
