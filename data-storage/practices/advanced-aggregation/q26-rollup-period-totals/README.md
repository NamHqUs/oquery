# Q26 - Sales totals by year, quarter, month, and grand total (ROLLUP)

**Section:** Advanced Aggregation · **Difficulty:** Hard · **Schema:** `dbo` · **Setup:** [setup.sql](./setup.sql)

## Problem

Produce sales totals at four levels in one result: month detail, quarter subtotal, year subtotal, and grand total.

## Rules and assumptions

- Quarter and month come from the sale date. Quarters are calendar quarters.
- `RowLevel` labels each row so the subtotal rows are easy to identify.

## Concept

`GROUP BY ROLLUP (year, quarter, month)` produces the grouping sets (year, quarter, month), (year, quarter), (year), and (). Subtotal rows have NULL in the rolled-up columns. `GROUPING()` tells a real NULL apart from a rolled-up NULL. Do not use column aliases in `GROUP BY`; repeat the expressions.

## Example

| SaleYear | SaleQuarter | SaleMonth | TotalSales | RowLevel        |
|---------:|------------:|----------:|-----------:|-----------------|
| NULL     | NULL        | NULL      | 900.00     | Grand total     |
| 2023     | NULL        | NULL      | 350.00     | Year subtotal   |
| 2023     | 4           | NULL      | 350.00     | Quarter subtotal|
| 2023     | 4           | 11        | 150.00     | Month detail    |
| 2023     | 4           | 12        | 200.00     | Month detail    |
| 2024     | NULL        | NULL      | 550.00     | Year subtotal   |
| 2024     | 1           | NULL      | 300.00     | Quarter subtotal|
| 2024     | 1           | 1         | 300.00     | Month detail    |
| 2024     | 2           | NULL      | 250.00     | Quarter subtotal|
| 2024     | 2           | 4         | 250.00     | Month detail    |

## Reference solution

```sql
USE Practice;
SELECT YEAR(SaleDate)           AS SaleYear,
       DATEPART(QUARTER, SaleDate) AS SaleQuarter,
       MONTH(SaleDate)          AS SaleMonth,
       SUM(Amount)              AS TotalSales,
       CASE
           WHEN GROUPING(YEAR(SaleDate)) = 1 THEN 'Grand total'
           WHEN GROUPING(DATEPART(QUARTER, SaleDate)) = 1 THEN 'Year subtotal'
           WHEN GROUPING(MONTH(SaleDate)) = 1 THEN 'Quarter subtotal'
           ELSE 'Month detail'
       END                      AS RowLevel
FROM dbo.Sales
GROUP BY ROLLUP (YEAR(SaleDate), DATEPART(QUARTER, SaleDate), MONTH(SaleDate))
ORDER BY SaleYear, SaleQuarter, SaleMonth;
```

## How to run

1. Run `setup.sql`.
2. Write your query against `dbo.Sales`, then compare with the example above. Check that the grand total is 900.00.
