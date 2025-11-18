// Infrastructure/DecimalConverterComaSeparator.cs
using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace AppPrediosDemo.Infrastructure
{
    public class DecimalConverterComaSeparator : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            // Convierte de decimal a string con coma como separador
            if (value is decimal decimalValue)
            {
                return decimalValue.ToString("0.####", CultureInfo.InvariantCulture).Replace(".", ",");
            }

            if (value is decimal?)
            {
                var nullableDecimal = (decimal?)value;
                if (nullableDecimal.HasValue)
                {
                    return nullableDecimal.Value.ToString("0.####", CultureInfo.InvariantCulture).Replace(".", ",");
                }
            }

            return string.Empty;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            // Convierte de string con coma a decimal
            if (value is string stringValue && !string.IsNullOrWhiteSpace(stringValue))
            {
                // Reemplaza coma por punto para el parsing
                var normalizado = stringValue.Replace(",", ".");
                
                if (decimal.TryParse(normalizado, CultureInfo.InvariantCulture, out var result))
                {
                    return result;
                }
            }

            return DependencyProperty.UnsetValue;
        }
    }
}
