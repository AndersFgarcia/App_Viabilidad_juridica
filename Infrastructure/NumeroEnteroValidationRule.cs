// Infrastructure/NumeroEnteroValidationRule.cs
using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows.Controls;

namespace AppPrediosDemo.Infrastructure
{
    public class NumeroEnteroValidationRule : ValidationRule
    {
        public override ValidationResult Validate(object value, CultureInfo cultureInfo)
        {
            var texto = value as string ?? string.Empty;

            // vacío = válido (campo opcional)
            if (string.IsNullOrWhiteSpace(texto))
                return ValidationResult.ValidResult;

            // Expresión regular: solo dígitos
            // ^\d+$
            if (Regex.IsMatch(texto, @"^\d+$"))
                return ValidationResult.ValidResult;

            return new ValidationResult(false, "Solo se permiten números enteros sin decimales");
        }
    }
}
