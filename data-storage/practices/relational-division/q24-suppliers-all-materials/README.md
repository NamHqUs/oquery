# Q24 - Suppliers who can provide ALL required materials for a project

**Section:** Relational Division · **Difficulty:** Expert · **Schema:** `dbo` · **Setup:** [setup.sql](./setup.sql)

## Problem

For a project (`@ProjectId = 1`), return the suppliers who can provide every required material. A material counts only if the supplier's offer is active.

## Rules and assumptions

- Duplicate requirement rows and duplicate supplier offers count once.
- `IsActive = 0` means the supplier cannot currently provide that material.

## Concept

Division with a filter. Collect the distinct required materials, collect the distinct **active** supplier offers for those materials, then keep suppliers whose distinct offered count equals the required count. Using `DISTINCT` on both sides prevents duplicates from inflating the count.

## Example

| SupplierId |
|-----------:|
| 1          |
| 4          |

Supplier 2 has no material 4. Supplier 3 has material 4 but it is inactive.

## Reference solution

```sql
USE Practice;
DECLARE @ProjectId int = 1;

WITH Required AS (
    SELECT DISTINCT MaterialId FROM dbo.ProjectMaterials WHERE ProjectId = @ProjectId
),
ActiveOffers AS (
    SELECT DISTINCT sm.SupplierId, sm.MaterialId
    FROM dbo.SupplierMaterials sm
    JOIN Required r ON r.MaterialId = sm.MaterialId
    WHERE sm.IsActive = 1
)
SELECT a.SupplierId
FROM ActiveOffers a
GROUP BY a.SupplierId
HAVING COUNT(*) = (SELECT COUNT(*) FROM Required)
ORDER BY a.SupplierId;
```

## How to run

1. Run `setup.sql`.
2. Write your query against `dbo.ProjectMaterials` and `dbo.SupplierMaterials`, then compare with the example above.
