using System.Data;
using MySqlConnector;

#nullable enable

namespace OQuery;

public sealed class MySqlDbSchemaLoader(string connectionString, string[] initializationScripts)
    : DbSchemaLoader("MySql", connectionString, initializationScripts, "`", "`")
{
    protected override string SqlGetColumns => """
        SELECT
            columns.TABLE_SCHEMA AS SchemaName,
            columns.TABLE_NAME AS TableName,
            columns.COLUMN_NAME AS ColumnName,
            columns.COLUMN_TYPE AS DataType,
            CASE WHEN columns.IS_NULLABLE = 'YES' THEN 1 ELSE 0 END AS IsNullable,
            CASE WHEN columns.COLUMN_KEY = 'PRI' THEN 1 ELSE 0 END AS IsPrimaryKey,
            CASE WHEN databaseObjects.TABLE_TYPE = 'VIEW' THEN 1 ELSE 0 END AS IsView
        FROM information_schema.columns AS columns
        INNER JOIN information_schema.tables AS databaseObjects
            ON databaseObjects.TABLE_SCHEMA = columns.TABLE_SCHEMA
            AND databaseObjects.TABLE_NAME = columns.TABLE_NAME
        WHERE columns.TABLE_SCHEMA = DATABASE()
        ORDER BY columns.TABLE_SCHEMA, columns.TABLE_NAME, columns.ORDINAL_POSITION;
        """;

    protected override string SqlGetRelationships => """
        SELECT
            CONCAT(kcu.CONSTRAINT_SCHEMA, '.', kcu.CONSTRAINT_NAME) AS RelationName,
            kcu.TABLE_SCHEMA AS SourceSchema,
            kcu.TABLE_NAME AS SourceTable,
            kcu.COLUMN_NAME AS SourceColumn,
            kcu.REFERENCED_TABLE_SCHEMA AS TargetSchema,
            kcu.REFERENCED_TABLE_NAME AS TargetTable,
            kcu.REFERENCED_COLUMN_NAME AS TargetColumn,
            kcu.ORDINAL_POSITION AS Ordinal,
            CASE WHEN EXISTS (
                SELECT 1
                FROM information_schema.statistics AS uniqueIndexes
                WHERE uniqueIndexes.TABLE_SCHEMA = kcu.TABLE_SCHEMA
                    AND uniqueIndexes.TABLE_NAME = kcu.TABLE_NAME
                    AND uniqueIndexes.NON_UNIQUE = 0
                    AND (SELECT COUNT(*)
                         FROM information_schema.statistics AS uniqueColumns
                         WHERE uniqueColumns.TABLE_SCHEMA = uniqueIndexes.TABLE_SCHEMA
                            AND uniqueColumns.TABLE_NAME = uniqueIndexes.TABLE_NAME
                            AND uniqueColumns.INDEX_NAME = uniqueIndexes.INDEX_NAME)
                        = (SELECT COUNT(*)
                           FROM information_schema.key_column_usage AS foreignColumns
                           WHERE foreignColumns.CONSTRAINT_SCHEMA = kcu.CONSTRAINT_SCHEMA
                            AND foreignColumns.CONSTRAINT_NAME = kcu.CONSTRAINT_NAME)
                    AND NOT EXISTS (
                        SELECT 1
                        FROM information_schema.key_column_usage AS foreignColumns
                        WHERE foreignColumns.CONSTRAINT_SCHEMA = kcu.CONSTRAINT_SCHEMA
                            AND foreignColumns.CONSTRAINT_NAME = kcu.CONSTRAINT_NAME
                            AND NOT EXISTS (
                                SELECT 1
                                FROM information_schema.statistics AS matchingColumns
                                WHERE matchingColumns.TABLE_SCHEMA = uniqueIndexes.TABLE_SCHEMA
                                    AND matchingColumns.TABLE_NAME = uniqueIndexes.TABLE_NAME
                                    AND matchingColumns.INDEX_NAME = uniqueIndexes.INDEX_NAME
                                    AND matchingColumns.COLUMN_NAME = foreignColumns.COLUMN_NAME
                            )
                    )
            ) THEN 1 ELSE 0 END AS IsUnique
        FROM information_schema.key_column_usage AS kcu
        WHERE kcu.TABLE_SCHEMA = DATABASE()
            AND kcu.REFERENCED_TABLE_NAME IS NOT NULL
        ORDER BY kcu.CONSTRAINT_NAME, kcu.ORDINAL_POSITION;
        """;

    public override IDbConnection CreateDbConnection()
        => new MySqlConnection(ConnectionString);
}
