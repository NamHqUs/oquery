# Q22 - Students enrolled in ALL required courses

**Section:** Relational Division · **Difficulty:** Hard · **Schema:** `dbo` · **Setup:** [setup.sql](./setup.sql)

## Problem

Return the students who are currently enrolled in every required course. Optional courses are ignored, and dropped enrollments do not count.

## Rules and assumptions

- "Required" means `Courses.IsRequired = 1`.
- Only `Status = 'Enrolled'` counts.
- Duplicate enrollment rows count once.

## Concept

Same division pattern as Q21: filter the rows that matter, count distinct required courses per student, and compare with the total number of required courses.

## Example

| StudentId |
|----------:|
| 1         |
| 3         |

Student 2 dropped Biology. Student 1's Art enrollment is optional and does not matter.

## Reference solution

```sql
USE Practice;
SELECT e.StudentId
FROM dbo.Enrollments e
JOIN dbo.Courses c ON c.CourseId = e.CourseId
WHERE c.IsRequired = 1
  AND e.Status = 'Enrolled'
GROUP BY e.StudentId
HAVING COUNT(DISTINCT e.CourseId) = (
    SELECT COUNT(*) FROM dbo.Courses WHERE IsRequired = 1
)
ORDER BY e.StudentId;
```

## How to run

1. Run `setup.sql`.
2. Write your query against `dbo.Enrollments` and `dbo.Courses`, then compare with the example above.
