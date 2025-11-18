// Infrastructure/DecimalInputBehavior.cs
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Text.RegularExpressions;

namespace AppPrediosDemo.Infrastructure
{
    public static class DecimalInputBehavior
    {
        public static readonly DependencyProperty AllowDecimalProperty =
            DependencyProperty.RegisterAttached(
                "AllowDecimal",
                typeof(bool),
                typeof(DecimalInputBehavior),
                new UIPropertyMetadata(false, OnAllowDecimalChanged));

        public static bool GetAllowDecimal(DependencyObject obj)
        {
            return (bool)obj.GetValue(AllowDecimalProperty);
        }

        public static void SetAllowDecimal(DependencyObject obj, bool value)
        {
            obj.SetValue(AllowDecimalProperty, value);
        }

        private static void OnAllowDecimalChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is TextBox textBox)
            {
                if ((bool)e.NewValue)
                {
                    textBox.PreviewTextInput += TextBox_PreviewTextInput;
                    DataObject.AddPastingHandler(textBox, TextBox_Paste);
                }
                else
                {
                    textBox.PreviewTextInput -= TextBox_PreviewTextInput;
                    DataObject.RemovePastingHandler(textBox, TextBox_Paste);
                }
            }
        }

        private static void TextBox_PreviewTextInput(object sender, TextCompositionEventArgs e)
        {
            var textBox = sender as TextBox;
            if (textBox == null) return;

            // Solo permite dígitos y coma
            if (!Regex.IsMatch(e.Text, @"^[0-9,]$"))
            {
                e.Handled = true;
                return;
            }

            // Evita múltiples comas
            if (e.Text == "," && textBox.Text.Contains(","))
            {
                e.Handled = true;
                return;
            }

            // Evita coma al inicio
            if (e.Text == "," && (textBox.SelectionStart == 0))
            {
                e.Handled = true;
                return;
            }

            // Limita a máximo 4 decimales después de la coma
            if (char.IsDigit(e.Text[0]))
            {
                var commaIndex = textBox.Text.IndexOf(',');
                if (commaIndex >= 0)
                {
                    // Cuenta los dígitos después de la coma
                    var decimalsCount = textBox.Text.Length - commaIndex - 1;
                    if (decimalsCount >= 4)
                    {
                        e.Handled = true;
                    }
                }
            }
        }

        private static void TextBox_Paste(object sender, DataObjectPastingEventArgs e)
        {
            var textBox = sender as TextBox;
            if (textBox == null) return;

            if (e.SourceDataObject.GetDataPresent(DataFormats.Text))
            {
                var text = (string)e.SourceDataObject.GetData(DataFormats.Text);

                // Solo permite dígitos y coma
                if (!Regex.IsMatch(text, @"^[0-9,]*$"))
                {
                    e.CancelCommand();
                    return;
                }

                // Evita múltiples comas
                if (text.Contains(",") && textBox.Text.Contains(","))
                {
                    e.CancelCommand();
                    return;
                }

                // Valida máximo 4 decimales
                if (text.Contains(","))
                {
                    var parts = text.Split(',');
                    if (parts.Length == 2 && parts[1].Length > 4)
                    {
                        e.CancelCommand();
                    }
                }
            }
            else
            {
                e.CancelCommand();
            }
        }
    }
}
