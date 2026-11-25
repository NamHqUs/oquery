# Q29 - Department sales compared with regional and company totals

**Section:** Advanced Aggregation · **Difficulty:** Expert · **Schema:** `dbo` · **Setup:** [setup.sql](./setup.sql)

## Problem

For each department in each region, compare its sales with the region's total and the company's total. Return the department's total, the region total, the company total, and the department's percentage of each.

## Rules and assumptions

- Sales are grouped by the sale's `RegionId`. A department that sells in two regions gets one row per region.
- Percentages are rounded to 2 decimals. `NULLIF` guards against division by zero.

## Concept

Two steps: aggregate to one row per department and region, then use window `SUM` over that result. `PARTITION BY RegionId` gives the regional total, and an empty `OVER ()` gives the company total. Aggregating first avoids repeating `SUM` over the raw rows.

## Example

| DepartmentId | RegionId | DeptRegionTotal | RegionTotal | CompanyTotal | PctOfRegion | PctOfCompany |
|-------------:|---------:|----------------:|------------:|-------------:|------------:|-------------:|
| 10           | 1        | 1500.00         | 3500.00     | 5800.00      | 42.86       | 25.86        |
| 20           | 1        | 2000.00         | 3500.00     | 5800.00      | 57.14       | 34.48        |
| 10           | 2        | 800.00          | 2300.00     | 5800.00      | 34.78       | 13.79        |
| 30           | 2        | 1500.00         | 2300.00     | 5800.00      | 65.22       | 25.86        |

## Reference solution

```sql
USE Practice;
WITH DeptRegion AS (
    SELECT DepartmentId, RegionId, SUM(Amount) AS DeptRegionTotal
    FROM dbo.Sales
    GROUP BY DepartmentId, RegionId
)
SELECT DepartmentId,
       RegionId,
       DeptRegionTotal,
       SUM(DeptRegionTotal) OVER (PARTITION BY RegionId) AS RegionTotal,
       SUM(DeptRegionTotal) OVER ()                      AS CompanyTotal,
       CAST(100.0 * DeptRegionTotal
            / NULLIF(SUM(DeptRegionTotal) OVER (PARTITION BY RegionId), 0) AS decimal(5, 2)) AS PctOfRegion,
       CAST(100.0 * DeptRegionTotal
            / NULLIF(SUM(DeptRegionTotal) OVER (), 0) AS decimal(5, 2))                       AS PctOfCompany
FROM DeptRegion
ORDER BY RegionId, DepartmentId;
```

## How to run

1. Run `setup.sql`.
2. Write your query against `dbo.Sales`, then compare with the example above.
