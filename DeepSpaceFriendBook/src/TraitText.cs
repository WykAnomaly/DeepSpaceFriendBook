using System.Globalization;
using System.Text;

namespace DeepSpaceFriendBook;

/// <summary>
/// 把特质描述里的数值表达式按当前等级算成最终值。
/// 例如 -(3-{Lv})、-15*{Lv}%、+3*{Lv}%。
/// 只处理数字、四则运算和括号，不改动周围文字。
/// </summary>
internal static class TraitText
{
	internal static string Format(string description, int level)
	{
		string text = (description ?? "").Replace("{Lv}", System.Math.Max(1, level).ToString(CultureInfo.InvariantCulture));
		return EvaluateNumericExpressions(text);
	}

	private static string EvaluateNumericExpressions(string text)
	{
		StringBuilder builder = new StringBuilder(text.Length);
		int index = 0;
		while (index < text.Length)
		{
			if (!IsExpressionStart(text, index))
			{
				builder.Append(text[index]);
				index++;
				continue;
			}
			int end = index;
			while (end < text.Length && IsExpressionChar(text[end]))
			{
				end++;
			}
			string raw = text.Substring(index, end - index);
			string expression = raw.TrimEnd();
			double value;
			if (expression.Length > 0 && HasOperator(expression) && TryEvaluate(expression, out value))
			{
				if (expression[0] == '+' && value >= 0.0)
				{
					builder.Append('+');
				}
				builder.Append(value.ToString("0.##", CultureInfo.InvariantCulture));
				builder.Append(raw.Substring(expression.Length));
				index = end;
				continue;
			}
			builder.Append(text[index]);
			index++;
		}
		return builder.ToString();
	}

	private static bool IsExpressionStart(string text, int index)
	{
		char c = text[index];
		if (index > 0 && (char.IsLetterOrDigit(text[index - 1]) || text[index - 1] == '_'))
		{
			return false;
		}
		if (c == ')' || char.IsDigit(c) || c == '.' || c == '(')
		{
			return true;
		}
		if (c == '+' || c == '-')
		{
			if (index + 1 >= text.Length)
			{
				return false;
			}
			char next = text[index + 1];
			return char.IsDigit(next) || next == '.' || next == '(';
		}
		return false;
	}

	private static bool IsExpressionChar(char c)
	{
		return char.IsDigit(c) || c == '.' || c == '+' || c == '-' || c == '*' || c == '/' || c == '(' || c == ')' || char.IsWhiteSpace(c);
	}

	private static bool HasOperator(string expression)
	{
		for (int i = 1; i < expression.Length; i++)
		{
			char c = expression[i];
			if (c == '*' || c == '/' || c == '+' || c == '-')
			{
				return true;
			}
		}
		return false;
	}

	private static bool TryEvaluate(string expression, out double value)
	{
		value = 0.0;
		int index = 0;
		if (!ParseAddSubtract(expression, ref index, out value))
		{
			return false;
		}
		SkipSpaces(expression, ref index);
		return index == expression.Length && !double.IsNaN(value) && !double.IsInfinity(value);
	}

	private static bool ParseAddSubtract(string expression, ref int index, out double value)
	{
		if (!ParseMultiplyDivide(expression, ref index, out value))
		{
			return false;
		}
		while (true)
		{
			SkipSpaces(expression, ref index);
			if (index >= expression.Length || (expression[index] != '+' && expression[index] != '-'))
			{
				return true;
			}
			char operation = expression[index++];
			double right;
			if (!ParseMultiplyDivide(expression, ref index, out right))
			{
				return false;
			}
			value = operation == '+' ? value + right : value - right;
		}
	}

	private static bool ParseMultiplyDivide(string expression, ref int index, out double value)
	{
		if (!ParseUnary(expression, ref index, out value))
		{
			return false;
		}
		while (true)
		{
			SkipSpaces(expression, ref index);
			if (index >= expression.Length || (expression[index] != '*' && expression[index] != '/'))
			{
				return true;
			}
			char operation = expression[index++];
			double right;
			if (!ParseUnary(expression, ref index, out right))
			{
				return false;
			}
			if (operation == '*')
			{
				value *= right;
			}
			else
			{
				if (System.Math.Abs(right) < 0.0000001)
				{
					return false;
				}
				value /= right;
			}
		}
	}

	private static bool ParseUnary(string expression, ref int index, out double value)
	{
		SkipSpaces(expression, ref index);
		bool negative = false;
		if (index < expression.Length && (expression[index] == '+' || expression[index] == '-'))
		{
			negative = expression[index] == '-';
			index++;
		}
		if (!ParsePrimary(expression, ref index, out value))
		{
			return false;
		}
		if (negative)
		{
			value = 0.0 - value;
		}
		return true;
	}

	private static bool ParsePrimary(string expression, ref int index, out double value)
	{
		value = 0.0;
		SkipSpaces(expression, ref index);
		if (index >= expression.Length)
		{
			return false;
		}
		if (expression[index] == '(')
		{
			index++;
			if (!ParseAddSubtract(expression, ref index, out value))
			{
				return false;
			}
			SkipSpaces(expression, ref index);
			if (index >= expression.Length || expression[index] != ')')
			{
				return false;
			}
			index++;
			return true;
		}
		int start = index;
		bool dot = false;
		while (index < expression.Length)
		{
			char c = expression[index];
			if (char.IsDigit(c))
			{
				index++;
				continue;
			}
			if (c == '.' && !dot)
			{
				dot = true;
				index++;
				continue;
			}
			break;
		}
		if (index == start)
		{
			return false;
		}
		return double.TryParse(expression.Substring(start, index - start), NumberStyles.Float, CultureInfo.InvariantCulture, out value);
	}

	private static void SkipSpaces(string expression, ref int index)
	{
		while (index < expression.Length && char.IsWhiteSpace(expression[index]))
		{
			index++;
		}
	}
}
