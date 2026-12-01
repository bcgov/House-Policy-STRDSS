using CsvHelper;
using StrDss.Common;
using System.Globalization;
using System.Text.RegularExpressions;

namespace StrDss.Service.CsvHelpers
{
    public class CsvHelperUtils
    {
        public static CsvReaderOptions GetOptions() => new()
        {
            FormatProvider = CultureInfo.InvariantCulture,
            Separator = ',',
            TrimWhitespace = true,
            SkipEmptyLines = true,
            ShouldSkipRecord = record =>
            {
                for (var i = 0; i < record.FieldCount; i++)
                {
                    if (!string.IsNullOrEmpty(record.GetString(i)))
                    {
                        return false;
                    }
                }

                return true;
            }
        };

        public static string[] GetLowercaseFieldsFromCsvHeaders(string[] headers)
        {
            var fields = new string[headers.Length];

            var i = 0;
            foreach (var header in headers)
            {
                fields[i] = Regex.Replace(header.ToLowerInvariant(), @"[\s]", string.Empty);
                i++;
            }

            return fields;
        }

        public static string GetBase64CsvString<T>(List<T> records) where T : class
        {
            var csvOptions = new CsvWriterOptions
            {
                FormatProvider = CultureInfo.CurrentCulture,
                HasHeader = true,
                Separator = ',',
                Quoting = CsvQuoting.WhenNeededOrWhitespace
            };

            using var ms = new MemoryStream();
            using var sr = new StreamWriter(ms);
            using var csvWriter = CsvWriter.Create(sr, csvOptions);

            csvWriter.WriteRecords(records);
            sr.Flush();

            return Convert.ToBase64String(ms.ToArray());
        }
    }
}
