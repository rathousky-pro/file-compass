using System.Windows;
namespace FileCompass {
    // Keep the native caption and resize frame: this is a document window,
    // not a modal dialog card. Theme refreshes must preserve its window controls.
    internal sealed class StandalonePreviewWindow : Window { }
}
