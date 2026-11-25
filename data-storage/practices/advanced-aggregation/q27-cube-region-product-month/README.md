# Q27 - Regional, product, and monthly sales combinations (CUBE)

**Section:** Advanced Aggregation · **Difficulty:** Hard · **Schema:** `dbo` · **Setup:** [setup.sql](./setup.sql)

## Problem

Return sales totals for every combination of Region, Product, and SaleMonth, including each subtotal combination. Label each row with its grouping level.

## Rules and assumptions

- `CUBE` produces all 2³ = 8 grouping sets, including ones with no columns (the grand total).
- `GroupingId` is `GROUPING_ID(Region, Product, SaleMonth)` as a bit mask: Region = 4, Product = 2, SaleMonth = 1. A bit set to 1 means that column is rolled up (NULL).

## Concept

`CUBE` is `ROLLUP` over every possible subset of the listed columns. Use `GROUPING_ID` to label rows, and filter on it when you need only some levels (for example, `GroupingId = 0` for detail rows).

## Example

Selected rows (all 8 grouping sets appear in the full result):

| Region | Product | SaleMonth | TotalAmount | GroupingId |
|--------|---------|----------:|------------:|-----------:|
| East   | A       | 1         | 100.00      | 0          |
| West   | B       | 2         | 100.00      | 0          |
| NULL   | A       | 1         | 220.00      | 4          |
| East   | NULL    | NULL      | 330.00      | 3          |
| NULL   | NULL    | 2         | 250.00      | 6          |
| NULL   | NULL    | NULL      | 550.00      | 7          |

## Reference solution

```sql
USE Practice;
SELECT Region,
       Product,
       SaleMonth,
       SUM(Amount) AS TotalAmount,
       GROUPING_ID(Region, Product, SaleMonth) AS GroupingId
FROM dbo.Sales
GROUP BY CUBE (Region, Product, SaleMonth)
ORDER BY GroupingId, Region, Product, SaleMonth;
```

## How to run

1. Run `setup.sql`.
2. Write your query against `dbo.Sales`. The grand total (GroupingId 7) should be 550.00, and there should be 8 distinct GroupingId values.
