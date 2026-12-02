using System;
using System.Globalization;

namespace Minimal.Mvvm.Wpf;

/// <summary>
/// Converts a string to <see cref="bool"/>: the result is <see langword="true"/> when the string has content.
/// </summary>
/// <remarks>
/// <para>
/// The converter is intended for conditions on the presence of text, such as routing the initial focus to the field
/// that is still empty. <see langword="null"/> and an empty string are always empty; a whitespace-only string counts
/// as empty by default, and <see cref="TreatWhitespaceAsEmpty"/> tells the two apart.
/// </para>
/// <para>
/// Only strings count as text: numbers and other values are treated as empty. Use <see cref="Invert"/> to check for
/// the absence of text instead of its presence.
/// </para>
/// </remarks>
public sealed class StringToBooleanConverter : ValueConverterBase<object?, bool, object?>
{
    /// <summary>
    /// Gets or sets a value indicating whether a whitespace-only string is treated as an empty one.
    /// </summary>
    public bool TreatWhitespaceAsEmpty { get; set; } = true;

    /// <summary>
    /// Gets or sets a value indicating whether the conversion result is inverted.
    /// </summary>
    public bool Invert { get; set; }

    /// <inheritdoc />
    protected override bool ConvertTo(object? value, object? parameter, CultureInfo culture)
    {
        bool hasText;
        if (value is not string text || text.Length == 0)
        {
            hasText = false;
        }
        else
        {
            hasText = !TreatWhitespaceAsEmpty || !string.IsNullOrWhiteSpace(text);
        }

        return Invert ? !hasText : hasText;
    }
}
