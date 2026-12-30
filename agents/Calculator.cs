using System.Globalization;

namespace LocalAgents;

/// <summary>
/// Reads and works out + - * / // % and brackets. Nothing else is accepted, so text
/// written by a model is never run as code.
/// </summary>
public static class Calculator
{
    private const int MaxLength = 200;  // also limits how deeply brackets can nest

    public static decimal Evaluate(string expression)
    {
        if (expression.Length > MaxLength)
            throw new FormatException("that expression is too long");

        var position = 0;
        var result = Sum();
        SkipSpaces();
        if (position != expression.Length)
            throw Invalid();
        return result;

        decimal Sum()
        {
            var value = Product();
            while (true)
            {
                if (Take("+")) value += Product();
                else if (Take("-")) value -= Product();
                else return value;
            }
        }

        decimal Product()
        {
            var value = Factor();
            while (true)
            {
                if (Take("*")) value *= Factor();
                else if (Take("//")) value = decimal.Floor(value / Factor());
                else if (Take("/")) value /= Factor();
                else if (Take("%")) value %= Factor();
                else return value;
            }
        }

        decimal Factor()
        {
            if (Take("-")) return -Factor();
            if (Take("("))
            {
                var value = Sum();
                if (!Take(")")) throw Invalid();
                return value;
            }

            SkipSpaces();
            var start = position;
            while (position < expression.Length
                   && (char.IsAsciiDigit(expression[position]) || expression[position] == '.'))
                position++;
            return decimal.TryParse(expression[start..position], NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture, out var number) ? number : throw Invalid();
        }

        bool Take(string symbol)
        {
            SkipSpaces();
            if (!expression.AsSpan(position).StartsWith(symbol)) return false;
            position += symbol.Length;
            return true;
        }

        void SkipSpaces()
        {
            while (position < expression.Length && char.IsWhiteSpace(expression[position]))
                position++;
        }

        static FormatException Invalid() => new("only numbers and + - * / // % ( ) are allowed");
    }
}
