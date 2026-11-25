# Q10 - Running totals and when cumulative sales exceed a target

**Section:** Window Functions · **Difficulty:** Expert · **Schema:** `dbo` · **Setup:** [setup.sql](./setup.sql)

## Problem

Calculate the running total of sales by date. Find the first sale at which the cumulative total goes above a target of 1000.

## Rules and assumptions

- Order sales by `SaleDate`, then `SaleId` as a tie-breaker.
- "Exceed" means strictly greater than the target.

## Concept

`SUM(Amount) OVER (ORDER BY ... ROWS UNBOUNDED PRECEDING)` gives the running total. Filter the running total with `WHERE`, then take the first row by order. Use `ROWS`, not the default `RANGE`, so duplicate dates do not share a running value.

## Example

Running totals: 300, 550, 950, **1150**, 1250, 1300. The first total above 1000 is at SaleId 4 (2024-01-04).

| SaleId | SaleDate   | Amount | CumulativeSales |
|-------:|------------|-------:|----------------:|
| 4      | 2024-01-04 | 200.00 | 1150.00         |

## Reference solution

```sql
USE Practice;
DECLARE @Target decimal(10, 2) = 1000;

WITH Running AS (
    SELECT SaleId, SaleDate, Amount,
           SUM(Amount) OVER (ORDER BY SaleDate, SaleId ROWS UNBOUNDED PRECEDING) AS CumulativeSales
    FROM dbo.Sales
)
SELECT TOP (1) SaleId, SaleDate, Amount, CumulativeSales
FROM Running
WHERE CumulativeSales > @Target
ORDER BY SaleDate, SaleId;
```

## How to run

1. Run `setup.sql`.
2. Write your query against `dbo.Sales`, then compare with the example above.
