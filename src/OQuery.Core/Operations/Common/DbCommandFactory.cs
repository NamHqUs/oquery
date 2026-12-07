using OQuery.Compilation.Models;
using System.Data;

namespace OQuery.Operations.Common;

/// <summary>Creates a database command with the dialect's text, command settings and parameters.</summary>
internal static class DbCommandFactory
{
    public static IDbCommand Create(
        IDbConnection dbConnection,
        ISqlDialect sqlDialect,
        string sqlQuery,
        IEnumerable<DbParameter> parameters)
    {
        var parameterList = parameters.ToArray();
        var prepared = sqlDialect.PrepareCommand(
            sqlQuery,
            parameterList.Select(parameter => (parameter.Name, parameter.Value)).ToArray());
        var commandText = prepared.CommandText;

        if (dbConnection.State != ConnectionState.Open)
            dbConnection.Open();

        var cmd = dbConnection.CreateCommand();
        sqlDialect.ConfigureCommand(cmd);
        cmd.CommandText = commandText;

        foreach (var e in prepared.Parameters)
        {
            var para = cmd.CreateParameter();
            para.ParameterName = e.Name;
            sqlDialect.ConfigureParameter(para, e.Value);
            cmd.Parameters.Add(para);
        }

        return cmd;
    }
}
