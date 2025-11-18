// Infrastructure/DecimalConComaValidationRule.cs
using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows.Controls;

namespace AppPrediosDemo.Infrastructure
{
    public class DecimalConComaValidationRule : ValidationRule
    {
        public override ValidationResult Validate(object value, CultureInfo cultureInfo)
        {
            var texto = value as string ?? string.Empty;

            // vacío = válido (campo opcional)
            if (string.IsNullOrWhiteSpace(texto))
                return ValidationResult.ValidResult;

            // Expresión regular: uno o más dígitos, opcionalmente seguidos de coma y hasta 4 dígitos
            // ^\d+(,\d{1,4})?$
            if (Regex.IsMatch(texto, @"^\d+(,\d{1,4})?$"))
                return ValidationResult.ValidResult;

            return new ValidationResult(false, "Formato inválido. Use números con coma como separador decimal. Máximo 4 decimales (ej: 123,4567)");
        }
    }
}
