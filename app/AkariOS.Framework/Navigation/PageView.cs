using System.Windows.Controls;

namespace AkariOS.Framework.Navigation;

/// <summary>
/// A page of the app: a plain UserControl shown in the shell's ContentControl. Not WPF's own Page, which only lives in
/// a Frame, whose journal keeps every page alive and answers Back keys by itself.
/// </summary>
public abstract class PageView : UserControl
{
}
