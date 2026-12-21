using System;
using System.ComponentModel;

namespace Zametek.View.ProjectPlan
{
    /// <summary>
    /// One choice of a quick pick: a command of the palette, or an activity of the dependency picker.
    /// </summary>
    public sealed class QuickPickItem
        : INotifyPropertyChanged
    {
        private bool m_IsChecked;

        public QuickPickItem(string title, string detail, Action<QuickPickItem> accept)
        {
            Title = title ?? throw new ArgumentNullException(nameof(title));
            Detail = detail ?? string.Empty;
            Accept = accept ?? throw new ArgumentNullException(nameof(accept));
        }

        public string Title { get; }

        /// <summary>
        /// The text at the right: the shortcut of a command, or the id of an activity. The search reads it too.
        /// </summary>
        public string Detail { get; }

        /// <summary>
        /// What a choice of the item does. It gets the item, so that it can set IsChecked.
        /// </summary>
        public Action<QuickPickItem> Accept { get; }

        public bool IsChecked
        {
            get => m_IsChecked;
            set
            {
                if (m_IsChecked != value)
                {
                    m_IsChecked = value;
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsChecked)));
                }
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;
    }
}
