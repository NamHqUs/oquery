# Q23 - Employees who possess ALL required skills for a position

**Section:** Relational Division · **Difficulty:** Hard · **Schema:** `dbo` · **Setup:** [setup.sql](./setup.sql)

## Problem

For a given position (`@PositionId = 10`, Data Engineer), return the employees who have every skill that the position requires. Extra skills are allowed.

## Rules and assumptions

- Duplicate skill rows for an employee count once.
- A position with no required skills matches every employee in this reference solution, so check that case if your data can contain one.

## Concept

Same division pattern. Join employee skills to the position's required skills, count distinct matched skills, and compare with the number of required skills. A `NOT EXISTS` version is also valid: keep employees for whom no required skill is missing.

## Example

| EmployeeId |
|-----------:|
| 1          |
| 3          |

Employee 2 is missing Spark (skill 3). Employee 1 has an extra skill (Azure), which is allowed.

## Reference solution

```sql
USE Practice;
DECLARE @PositionId int = 10;

SELECT es.EmployeeId
FROM dbo.EmployeeSkills es
JOIN dbo.PositionSkills ps
  ON ps.SkillId = es.SkillId
 AND ps.PositionId = @PositionId
GROUP BY es.EmployeeId
HAVING COUNT(DISTINCT es.SkillId) = (
    SELECT COUNT(*) FROM dbo.PositionSkills WHERE PositionId = @PositionId
)
ORDER BY es.EmployeeId;
```

## How to run

1. Run `setup.sql`.
2. Write your query against `dbo.EmployeeSkills` and `dbo.PositionSkills`, then compare with the example above.
