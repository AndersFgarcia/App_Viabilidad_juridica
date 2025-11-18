// Infrastructure/IntegerInputBehavior.cs
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Text.RegularExpressions;

namespace AppPrediosDemo.Infrastructure
{
    public static class IntegerInputBehavior
    {
        public static readonly DependencyProperty AllowIntegerProperty =
            DependencyProperty.RegisterAttached(
                "AllowInteger",
                typeof(bool),
                typeof(IntegerInputBehavior),
                new UIPropertyMetadata(false, OnAllowIntegerChanged));

        public static bool GetAllowInteger(DependencyObject obj)
        {
            return (bool)obj.GetValue(AllowIntegerProperty);
        }

        public static void SetAllowInteger(DependencyObject obj, bool value)
        {
            obj.SetValue(AllowIntegerProperty, value);
        }

        private static void OnAllowIntegerChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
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

            // Solo permite dígitos (0-9)
            if (!Regex.IsMatch(e.Text, @"^[0-9]$"))
            {
                e.Handled = true;
            }
        }

        private static void TextBox_Paste(object sender, DataObjectPastingEventArgs e)
        {
            var textBox = sender as TextBox;
            if (textBox == null) return;

            if (e.SourceDataObject.GetDataPresent(DataFormats.Text))
            {
                var text = (string)e.SourceDataObject.GetData(DataFormats.Text);

                // Solo permite dígitos (0-9)
                if (!Regex.IsMatch(text, @"^[0-9]*$"))
                {
                    e.CancelCommand();
                }
            }
            else
            {
                e.CancelCommand();
            }
        }
    }
}
