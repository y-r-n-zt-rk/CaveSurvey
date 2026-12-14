using System.Globalization;
using Microsoft.VisualBasic.FileIO;
using CaveSurvey.Models;
using System.Text;

namespace CaveSurvey.Services;

public static class SurveyCsvService
{
    private static readonly string[] ExpectedHeaders =
    {
        "From",
        "To",
        "Distance",
        "Compass",
        "Inclination",
        "L",
        "R",
        "U",
        "D",
        "Notes"
    };

    public static List<SurveyShot> Read(Stream stream)
    {
        var shots = new List<SurveyShot>();

        using var parser = new TextFieldParser(stream);

        parser.TextFieldType = FieldType.Delimited;

        parser.SetDelimiters(",");

        parser.HasFieldsEnclosedInQuotes = true;

        parser.TrimWhiteSpace = true;

        // Read and validate column headers.

        if (parser.EndOfData)
        {
            throw new FormatException(
                "The CSV file is empty.");
        }

        var headers = parser.ReadFields();

        ValidateHeaders(headers);

        // Read survey rows.

        while (!parser.EndOfData)
        {
            long lineNumber = parser.LineNumber;

            string[]? fields;

            try
            {
                fields = parser.ReadFields();
            }
            catch (MalformedLineException)
            {
                throw new FormatException(
                    $"Invalid CSV format at line {lineNumber}.");
            }

            if (fields == null)
                continue;

            if (fields.All(string.IsNullOrWhiteSpace))
                continue;

            if (fields.Length != ExpectedHeaders.Length)
            {
                throw new FormatException(
                    $"Line {lineNumber}: Expected 10 columns, " +
                    $"but found {fields.Length}.");
            }

            var shot = new SurveyShot
            {
                RowOrder = shots.Count,

                From = fields[0],

                To = fields[1],

                Distance = ParseNumber(
                    fields[2], "Distance", lineNumber),

                Compass = ParseNumber(
                    fields[3], "Compass", lineNumber),

                Inclination = ParseNumber(
                    fields[4], "Inclination", lineNumber),

                L = ParseNumber(
                    fields[5], "L", lineNumber),

                R = ParseNumber(
                    fields[6], "R", lineNumber),

                U = ParseNumber(
                    fields[7], "U", lineNumber),

                D = ParseNumber(
                    fields[8], "D", lineNumber),

                Notes = fields[9]
            };
            
            if (shot.IsAnchorPoint && shot.IsWallShot)
            {
                throw new FormatException(
                    $"Line {lineNumber}: A shot cannot be both " +
                    "an anchor point and a wall shot.");
            }

            if (shot.IsAnchorPoint &&
                (shot.L.HasValue ||
                 shot.R.HasValue ||
                 shot.U.HasValue ||
                 shot.D.HasValue))
            {
                throw new FormatException(
                    $"Line {lineNumber}: Anchor points must not " +
                    "contain LRUD measurements.");
            }

            shots.Add(shot);
        }

        if (shots.Count == 0)
        {
            throw new FormatException(
                "The CSV file contains no survey data.");
        }

        return shots;
    }

    private static void ValidateHeaders(string[]? headers)
    {
        if (headers == null ||
            headers.Length != ExpectedHeaders.Length)
        {
            throw new FormatException(
                "The CSV file must contain these columns:\n" +
                string.Join(", ", ExpectedHeaders));
        }

        for (int i = 0; i < ExpectedHeaders.Length; i++)
        {
            if (!string.Equals(
                    headers[i].Trim(),
                    ExpectedHeaders[i],
                    StringComparison.OrdinalIgnoreCase))
            {
                throw new FormatException(
                    $"Invalid column {i + 1}.\n" +
                    $"Expected: {ExpectedHeaders[i]}\n" +
                    $"Found: {headers[i]}");
            }
        }
    }

    private static double? ParseNumber(
        string value,
        string column,
        long lineNumber)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        bool parsed = double.TryParse(
            value,
            NumberStyles.Float,
            CultureInfo.InvariantCulture,
            out double number);

        if (!parsed || !double.IsFinite(number))
        {
            throw new FormatException(
                $"Line {lineNumber}, column {column}: " +
                $"'{value}' is not a valid number.");
        }

        return number;
    }
    
    //exporting
    
    public static string Write(List<SurveyShot> shots)
    {
        var csv = new StringBuilder();

        csv.AppendLine(string.Join(",", ExpectedHeaders));

        foreach (var shot in shots.OrderBy(s => s.RowOrder))
        {
            string[] fields =
            {
                EscapeField(shot.From),

                EscapeField(shot.To),

                FormatNumber(shot.Distance),

                FormatNumber(shot.Compass),

                FormatNumber(shot.Inclination),

                FormatNumber(shot.L),

                FormatNumber(shot.R),

                FormatNumber(shot.U),

                FormatNumber(shot.D),

                EscapeField(shot.Notes)
            };

            csv.AppendLine(string.Join(",", fields));
        }

        return csv.ToString();
    }

    private static string FormatNumber(double? value)
    {
        return value?.ToString(
            CultureInfo.InvariantCulture) ?? "";
    }

    private static string EscapeField(string value)
    {
        if (string.IsNullOrEmpty(value))
            return "";

        if (value.Contains(',') ||
            value.Contains('"') ||
            value.Contains('\n') ||
            value.Contains('\r'))
        {
            return "\"" +
                   value.Replace("\"", "\"\"") +
                   "\"";
        }

        return value;
    }
}
