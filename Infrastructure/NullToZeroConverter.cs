// Infrastructure/NullToZeroConverter.cs
using System;
using System.Globalization;
using System.Windows.Data;

namespace AppPrediosDemo.Infrastructure
{
    /// <summary>
    /// Convierte null a 0 y 0 a null para permitir limpiar la selección en ComboBox
    /// Soporta int? y byte?
    /// </summary>
    public class NullToZeroConverter : IValueConverter
    {
        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            // De modelo (int? o byte? null) a UI (int 0 o byte 0)
            if (value == null)
                return 0;
            
            if (value is int intValue)
                return intValue;
            
            // Verificar si es int? usando as
            var nullableInt = value as int?;
            if (nullableInt.HasValue)
                return nullableInt.Value;
            
            if (value is byte byteValue)
                return byteValue;
            
            // Verificar si es byte? usando as
            var nullableByte = value as byte?;
            if (nullableByte.HasValue)
                return nullableByte.Value;
            
            return 0;
        }

        public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            // De UI (int 0 o byte 0) a modelo (int? null o byte? null)
            if (value is int intValue)
            {
                // Si es 0, retornar null para limpiar la selección
                if (intValue == 0)
                    return null;
                
                // Si el targetType es byte?, convertir a byte
                if (targetType == typeof(byte?))
                    return (byte?)intValue;
                
                return intValue;
            }
            
            // Verificar si es int? usando as
            var nullableInt = value as int?;
            if (nullableInt.HasValue)
            {
                if (nullableInt.Value == 0)
                    return null;
                
                if (targetType == typeof(byte?))
                    return (byte?)nullableInt.Value;
                
                return nullableInt;
            }
            
            if (value is byte byteValue)
            {
                return byteValue == 0 ? null : (byte?)byteValue;
            }
            
            // Verificar si es byte? usando as
            var nullableByte = value as byte?;
            if (nullableByte.HasValue)
            {
                return nullableByte.Value == 0 ? null : nullableByte;
            }
            
            return null;
        }
    }
}

