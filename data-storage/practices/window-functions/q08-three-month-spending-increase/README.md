# Q08 - Customers whose spending increased three consecutive months

**Section:** Window Functions · **Difficulty:** Expert · **Schema:** `dbo` · **Setup:** [setup.sql](./setup.sql)

## Problem

Find customers whose monthly spending increased for 3 consecutive months. Return the customer, the first month of the streak (the baseline month), the last month, and the number of increases.

## Rules and assumptions

- "Increased" means this month's total is greater than the previous month's total.
- Months must be calendar-consecutive. A month with no purchases breaks the streak.
- A streak needs at least 3 increases, so it covers at least 4 months.

## Concept

1. Aggregate to one row per customer and month.
2. Use `LAG` for the previous month's total and month.
3. Flag each increase, then number streaks with a running count of non-increase rows.
4. Keep streaks with 3 or more increases.

## Example

| CustomerId | StreakFromMonth | StreakToMonth | IncreaseMonths |
|-----------:|-----------------|---------------|---------------:|
| 1          | 2024-01-01      | 2024-04-01    | 3              |

Customer 2 has only one increase in each streak. Customer 3 has a missing March.

## Reference solution

```sql
USE Practice;
WITH Monthly AS (
    SELECT CustomerId,
           DATEFROMPARTS(YEAR(PurchaseDate), MONTH(PurchaseDate), 1) AS MonthStart,
           SUM(Amount) AS MonthlyTotal
    FROM dbo.Purchases
    GROUP BY CustomerId, DATEFROMPARTS(YEAR(PurchaseDate), MONTH(PurchaseDate), 1)
),
Compared AS (
    SELECT CustomerId, MonthStart, MonthlyTotal,
           LAG(MonthStart)   OVER (PARTITION BY CustomerId ORDER BY MonthStart) AS PrevMonth,
           LAG(MonthlyTotal) OVER (PARTITION BY CustomerId ORDER BY MonthStart) AS PrevTotal
    FROM Monthly
),
Flagged AS (
    SELECT *,
           CASE WHEN PrevMonth IS NOT NULL
                 AND DATEDIFF(MONTH, PrevMonth, MonthStart) = 1
                 AND MonthlyTotal > PrevTotal
                THEN 1 ELSE 0 END AS IsIncrease
    FROM Compared
),
Streaks AS (
    SELECT *,
           SUM(CASE WHEN IsIncrease = 0 THEN 1 ELSE 0 END)
               OVER (PARTITION BY CustomerId ORDER BY MonthStart ROWS UNBOUNDED PRECEDING) AS StreakId
    FROM Flagged
)
SELECT CustomerId,
       MIN(CASE WHEN IsIncrease = 1 THEN PrevMonth END) AS StreakFromMonth,
       MAX(MonthStart)                                  AS StreakToMonth,
       SUM(IsIncrease)                                  AS IncreaseMonths
FROM Streaks
GROUP BY CustomerId, StreakId
HAVING SUM(IsIncrease) >= 3
ORDER BY CustomerId, StreakFromMonth;
```

## How to run

1. Run `setup.sql`.
2. Write your query against `dbo.Purchases`, then compare with the example above.
