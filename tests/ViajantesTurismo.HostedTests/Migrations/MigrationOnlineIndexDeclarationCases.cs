namespace ViajantesTurismo.HostedTests.Migrations;

/// <summary>Online index declarations the governed executor must refuse before it reads a database.</summary>
public static class MigrationOnlineIndexDeclarationCases
{
    private const string Target = """
        "schema":"migration_fixture","table":"online_entries","name":"online_entries_category","unique":false
        """;

    private static string Declare(string members) =>
        "{" + Target + (members.Length == 0 ? string.Empty : "," + members.Replace('\'', '"')) + "}";

    /// <summary>One declaration for every rule that bounds identifiers, keys, included columns, and text filters.</summary>
    public static TheoryData<string> Invalid
    {
        get
        {
            var manyColumns = string.Join(',', Enumerable.Range(1, 33).Select(static position => $"'c{position}'"));
            var fullKey = string.Join(',', Enumerable.Range(1, 32).Select(static position => $"'c{position}'"));
            var manyValues = string.Join(',', Enumerable.Range(1, 33).Select(static position => $"'v{position}'"));
            var longName = new string('a', 64);
            var longToken = new string('a', 129);
            return
            [
                """{"schema":"Migration","table":"online_entries","name":"online_entries_category","unique":false,"columns":["category"]}""",
                """{"schema":"","table":"online_entries","name":"online_entries_category","unique":false,"columns":["category"]}""",
                """{"schema":"1fixture","table":"online_entries","name":"online_entries_category","unique":false,"columns":["category"]}""",
                """{"schema":"migration_fixture","table":"online-entries","name":"online_entries_category","unique":false,"columns":["category"]}""",
                $$"""{"schema":"migration_fixture","table":"online_entries","name":"{{longName}}","unique":false,"columns":["category"]}""",
                """{"schema":"migration_fixture","table":"online_entries","name":"online_entries","unique":false,"columns":["category"]}""",
                Declare(string.Empty),
                Declare("'columns':['category'],'keys':[{'column':'category'}]"),
                Declare("'columns':[]"),
                Declare("'columns':[" + manyColumns + "]"),
                Declare("'keys':[null]"),
                Declare("'keys':[{'column':'Category'}]"),
                Declare("'keys':[{'column':'category','jsonProperty':'not a token'}]"),
                Declare("'keys':[{'column':'category','jsonProperty':''}]"),
                Declare("'keys':[{'column':'category','jsonProperty':'" + longToken + "'}]"),
                Declare("'columns':['category','category']"),
                Declare("'columns':['category'],'include':[]"),
                Declare("'columns':[" + fullKey + "],'include':['id']"),
                Declare("'columns':['category'],'include':['Id']"),
                Declare("'columns':['category'],'include':['id','id']"),
                Declare("'columns':['category'],'include':['category']"),
                Declare("'columns':['category'],'textFilter':{'column':'Kind','values':['a']}"),
                Declare("'columns':['category'],'textFilter':{'column':'kind','values':[]}"),
                Declare("'columns':['category'],'textFilter':{'column':'kind','values':[" + manyValues + "]}"),
                Declare("'columns':['category'],'textFilter':{'column':'kind','values':['not a token']}"),
                Declare("'columns':['category'],'textFilter':{'column':'kind','values':['a','a']}")
            ];
        }
    }
}
