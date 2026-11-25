# Q06 - Top 3 highest-paid employees per department, including ties

**Section:** Window Functions · **Difficulty:** Hard · **Schema:** `dbo` · **Setup:** [setup.sql](./setup.sql)

## Problem

In each department, return the employees whose salary is in the top 3 salary positions, including everyone tied with the 3rd position.

## Rules and assumptions

- This uses **`RANK`** (rows with ties), not `DENSE_RANK`. If you choose `DENSE_RANK` (top 3 distinct salaries), the result changes: it would include Dan at 7000 for department 1.
- Employees with a NULL salary are excluded.

## Concept

`RANK() OVER (PARTITION BY dept ORDER BY salary DESC)` gives tied rows the same rank and skips the next rank after a tie. Filter `rank <= 3`.

## Example

| DepartmentId | FullName | Salary  | SalaryRank |
|-------------:|----------|--------:|-----------:|
| 1            | Alice    | 9000.00 | 1          |
| 1            | Bob      | 8000.00 | 2          |
| 1            | Carol    | 8000.00 | 2          |
| 2            | Frank    | 5000.00 | 1          |
| 2            | Grace    | 4000.00 | 2          |

Dan (7000, rank 4) is excluded. Heidi (NULL salary) is excluded.

## Reference solution

```sql
USE Practice;
SELECT DepartmentId, FullName, Salary, SalaryRank
FROM (
    SELECT DepartmentId, FullName, Salary,
           RANK() OVER (PARTITION BY DepartmentId ORDER BY Salary DESC) AS SalaryRank
    FROM dbo.Employees
    WHERE Salary IS NOT NULL
) ranked
WHERE SalaryRank <= 3
ORDER BY DepartmentId, SalaryRank, FullName;
```

## How to run

1. Run `setup.sql`.
2. Write your query against `dbo.Employees`, then compare with the example above.
