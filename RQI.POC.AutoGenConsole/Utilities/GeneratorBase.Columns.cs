namespace RQI.POC.AutoGenConsole.Utilities
{
    using RQI.POC.AutoGen.Models.Base;
    using System;
    using System.Collections.Generic;
    using System.Text;

    public partial class GeneratorBase
    {
        public string BuildColumns(Table tableItem, out List<Column> foreignKeyColumns)
        {
            var sb = new StringBuilder();
            foreignKeyColumns = new List<Column>();

            foreach (var column in tableItem.Columns)
            {
                if (column.IsHistorical) continue;

                sb.AppendLine("");
                if (column.IsForeignKey)
                {
                    foreignKeyColumns.Add(column);
                    sb.AppendLine($"\t[ForeignKey(\"{column.ForeignKeyClassName}\")]");
                }
                if (column.AutoIncrement)
                {
                    sb.AppendLine($"\t[DatabaseGenerated(DatabaseGeneratedOption.Identity){AddKey(column.IsPK)}]");
                }
                else if (column.IsPK)
                {
                    sb.AppendLine($"\t[Key]");
                }
                if (IsRowVersion(column.DataType))
                {
                    // EF Core then treats it as a concurrency token that the database generates: it is never
                    // written, and an UPDATE or DELETE only succeeds while it still has the value that was read.
                    sb.AppendLine("\t[Timestamp]");
                }
                sb.AppendLine($"\t[Column(\"{column.Name}\", TypeName=\"{column.ColumnTypeName}\"){AddRequired(!column.IsNullable)}]");
                sb.AppendLine($"\tpublic virtual {column.SysType}{GetQuestionMarkIfNullable(column)} {column.CleanName} {{ get; set; }}{GetNullForgivingInitializer(IsReferenceType(column.SysType), column.IsNullable)}");
            }

            return sb.ToString();
        }

        /// <summary>A SQL Server rowversion column, which INFORMATION_SCHEMA reports as "timestamp".</summary>
        private static bool IsRowVersion(string dataType)
        {
            return string.Equals(dataType, "timestamp", StringComparison.OrdinalIgnoreCase)
                || string.Equals(dataType, "rowversion", StringComparison.OrdinalIgnoreCase);
        }

        public string GetQuestionMarkIfNullable(Column column)
        {
            return column.IsNullable ? "?" : string.Empty;
        }

        /// <summary>
        /// With nullableReferenceTypes on, a reference type that cannot be null (a NOT NULL string or byte[] column,
        /// or the navigation of a NOT NULL foreign key) is initialized with <c>null!</c>, the EF Core pattern: EF
        /// sets it when it reads the row, and the compiler no longer warns that it is null after the constructor.
        /// </summary>
        private static string GetNullForgivingInitializer(bool isReferenceType, bool isNullable)
        {
            return RQI.POC.AutoGen.Utilities.NullableReferenceTypes && !isNullable && isReferenceType ? " = null!;" : string.Empty;
        }

        private static bool IsReferenceType(string sysType)
        {
            return sysType == "string" || sysType == "byte[]";
        }

        public string BuildColumns(UserDefinedType udType)
        {
            if (!udType.IsTableType) return BuildUserTypeDefinition(udType);

            var sb = new StringBuilder();
            foreach (var definition in udType.Definitions)
            {
                if (definition.IsHistorical) continue;
                sb.AppendLine("");
                sb.AppendLine($"\t[Column(\"{definition.Name}\", TypeName=\"{definition.DataType}\"){AddRequired(!definition.IsNullable)}]");
                // ** Value types keep their historical non-nullable type; with nullableReferenceTypes on, a nullable
                // ** string or byte[] is marked with ? and a NOT NULL one is initialized with null!
                var nullableReference = RQI.POC.AutoGen.Utilities.NullableReferenceTypes && definition.IsNullable && IsReferenceType(definition.SysType) ? "?" : string.Empty;
                sb.AppendLine($"\tpublic virtual {definition.SysType}{nullableReference} {definition.CleanName} {{ get; set; }}{GetNullForgivingInitializer(IsReferenceType(definition.SysType), definition.IsNullable)}");
            }
            return sb.ToString();
        }

        private string BuildUserTypeDefinition(UserDefinedType definition)
        {
            var sb = new StringBuilder();

            sb.AppendLine($"\t[Column(\"{definition.Name}\", TypeName=\"{definition.DataType}\"){AddRequired(!definition.IsNullable)}]");
            sb.AppendLine($"\tpublic {definition.UTSysType} Value {{ get; set; }} = default!;");

            return sb.ToString();
        }

        private string AddKey(bool isPK)
        {
            return isPK ? ", Key" : string.Empty;
        }

        private string AddRequired(bool isRequired)
        {
            return isRequired ? ", Required" : string.Empty;
        }

        public string BuildForeighKeys(List<Column> foreignKeyColumns, string tableSchema)
        {
            var sb = new StringBuilder();
            if (foreignKeyColumns.Count > 0)
            {
                sb.AppendLine("\t#region Foreign Keys");
                foreach (var foreignKeyColumn in foreignKeyColumns)
                {
                    sb.AppendLine($"\tpublic virtual {GetSchemaName(tableSchema, foreignKeyColumn.ForeignKeyTableSchemaName)}{foreignKeyColumn.ForeignKeyClassName}{GetQuestionMarkIfNullable(foreignKeyColumn)} {foreignKeyColumn.ForeignKeyClassName} {{ get; set; }}{GetNullForgivingInitializer(true, foreignKeyColumn.IsNullable)}");
                }
                sb.AppendLine("\t#endregion");
            }
            return sb.ToString();
        }

        private string GetSchemaName(string tableSchema, string fkSchema)
        {
            if (tableSchema.Equals(fkSchema, StringComparison.OrdinalIgnoreCase))
            {
                return string.Empty;
            }
            else
            {
                return $"{fkSchema}.";
            }
        }
    }
}