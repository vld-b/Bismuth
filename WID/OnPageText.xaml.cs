using Microsoft.UI.Xaml.Controls;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Foundation;
using Windows.Foundation.Collections;
using Windows.Storage.Streams;
using Windows.UI;
using Windows.UI.Text;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;
using Windows.UI.Xaml.Data;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Navigation;

// The Blank Page item template is documented at https://go.microsoft.com/fwlink/?LinkId=234238

namespace WID
{
    /// <summary>
    /// An empty page that can be used on its own or navigated to within a Frame.
    /// </summary>
    public sealed partial class OnPageText : Grid, IOnPageItem
    {
        public int id { get; private set; }
        public TextData txtData;
        public RichEditBox TextBox;
        private Point? mousePos;
        private NotebookPage containingPage;
        private double oldX = -1d, oldY = -1d;
        private double oldWidth = -1d, oldHeight = -1d;
        public bool hasBeenModifiedSinceSave { get; set; } = false;
        private bool hasLoadedFromFile = false;
        public EventHandler? TextBoxGotFocus;
        public EventHandler<object>? TextBoxBoundsChanged;
        public EventHandler? TextBoxLostFocus;
        public ScrollViewer pageContainer { get; private set; }

        public OnPageText(int id, TextData textData, NotebookPage containingPage, ScrollViewer pageContainer)
        {
            this.InitializeComponent();
            this.id = id;
            this.txtData = textData;
            this.TextBox = reb;
            this.Width = textData.width;
            this.Height = textData.height;
            Canvas.SetTop(this, textData.top);
            Canvas.SetLeft(this, textData.left);
            this.containingPage = containingPage;
            this.pageContainer = pageContainer;

            ITextCharacterFormat format = reb.Document.GetDefaultCharacterFormat();
            format.Size = 27f;
            reb.Document.SetDefaultCharacterFormat(format);

            btMove.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler(StartDraggingText), true);
            btMove.AddHandler(UIElement.PointerMovedEvent, new PointerEventHandler(ContinueDraggingText), true);
            btMove.AddHandler(UIElement.PointerReleasedEvent, new PointerEventHandler(StopDraggingText), true);

            btResize.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler(StartResizeText), true);
            btResize.AddHandler(UIElement.PointerMovedEvent, new PointerEventHandler(ContinueResizeText), true);
            btResize.AddHandler(UIElement.PointerReleasedEvent, new PointerEventHandler(StopResizeText), true);
        }

        public void SaveToStream(IRandomAccessStream stream)
        {
            reb.Document.SaveToStream(Windows.UI.Text.TextGetOptions.FormatRtf, stream);
        }

        public void LoadFromStream(IRandomAccessStream stream)
        {
            reb.Document.LoadFromStream(Windows.UI.Text.TextSetOptions.FormatRtf, stream);
        }

        public NotebookPage RemoveTextFromPage()
        {
            containingPage.RemoveOnPageItemFromPage(this);
            return containingPage;
        }

        public double Top { get => Canvas.GetTop(this); }

        public double Left { get => Canvas.GetLeft(this); }

        public void SetPos(double left, double top)
        {
            Canvas.SetLeft(this, left);
            Canvas.SetTop(this, top);
        }

        public void SetDimensions(double width, double height)
        {
            this.Width = width;
            this.Height = height;
        }

        public void SetIsSelectable(bool isSelectable)
        {
            IsHitTestVisible = isSelectable;
            btResize.Visibility = isSelectable ? Visibility.Visible : Visibility.Collapsed;
            btMove.Visibility = btResize.Visibility;
            bdText.BorderBrush = isSelectable ? (SolidColorBrush)Application.Current.Resources["SystemControlHighlightAccentBrush"] : new SolidColorBrush(Colors.Transparent);
        }

        public int GetContainingPageId() => containingPage.id;

        public int GetId() => id;

        public Rect GetItemBounds() => new Rect(Left, Top, Width, Height);

        public string FileName { get => "text" + (id == 0 ? "" : (" (" + id + ")")) + ".rtf"; }

        public bool HasBeenModified { set { this.hasBeenModifiedSinceSave = value; } }

        private void StartDraggingText(object sender, PointerRoutedEventArgs e)
        {
            e.Handled = true;
            pageContainer.HorizontalScrollMode = ScrollMode.Disabled;
            pageContainer.VerticalScrollMode = ScrollMode.Disabled;

            oldX = Left;
            oldY = Top;
            mousePos = e.GetCurrentPoint(containingPage).Position;
            ((UIElement)sender).CapturePointer(e.Pointer);
        }

        private void ContinueDraggingText(object sender, PointerRoutedEventArgs e)
        {
            if (mousePos is not null)
            {
                e.Handled = true;

                Point currentPos = e.GetCurrentPoint(containingPage).Position;
                double distanceOfLeftMargin = 0.0d;
                bool snapToMargin = false;

                TextBoxBoundsChanged?.Invoke(this, txtData);

                if (containingPage.hasPattern && containingPage.currentPattern!.margin.hasLeft)
                {
                    distanceOfLeftMargin = (double)containingPage.currentPattern.margin.left * containingPage.Width;
                    Point mousePosRelativeToMoveBtn = e.GetCurrentPoint(btMove).Position;
                    if (Math.Abs(Left - distanceOfLeftMargin) < 25.0d && Math.Abs(mousePosRelativeToMoveBtn.X) < 30.0d)
                        snapToMargin = true;
                }

                Canvas.SetTop(this, Math.Max(0, Math.Min(containingPage.Height - this.Height, oldY + currentPos.Y - mousePos.Value.Y)));
                if (snapToMargin)
                    Canvas.SetLeft(this, Math.Max(0, Math.Min(containingPage.Width - this.Width, distanceOfLeftMargin)));
                else
                    Canvas.SetLeft(this, Math.Max(0, Math.Min(containingPage.Width - this.Width, oldX + currentPos.X - mousePos.Value.X)));

                //if (oldY != Top)
                //    mousePos = new Point(mousePos.Value.X, currentPos.Y);
                //if (oldX != Left)
                //    mousePos = new Point(currentPos.X, mousePos.Value.Y);
            }
        }

        private void StopDraggingText(object sender, PointerRoutedEventArgs e)
        {
            e.Handled = true;
            pageContainer.HorizontalScrollMode = ScrollMode.Enabled;
            pageContainer.VerticalScrollMode = ScrollMode.Enabled;
            containingPage.undoRedoSystem.AddToUndoStack(new UndoMoveOnPageElement(this, oldX, oldY, containingPage.undoRedoSystem));
            oldX = -1d;
            oldY = -1d;
            mousePos = null;
            ((UIElement)sender).ReleasePointerCapture(e.Pointer);
        }

        private void StartResizeText(object sender, PointerRoutedEventArgs e)
        {
            oldWidth = this.Width;
            oldHeight = this.Height;
            mousePos = e.GetCurrentPoint(containingPage).Position;
            ((UIElement)sender).CapturePointer(e.Pointer);
        }

        private void ContinueResizeText(object sender, PointerRoutedEventArgs e)
        {
            if (mousePos is not null)
            {
                Point currentPos = e.GetCurrentPoint(containingPage).Position;

                double distanceOfRightMargin = 0.0d;
                bool snapToMargin = false;

                TextBoxBoundsChanged?.Invoke(this, txtData);

                if (containingPage.hasPattern && containingPage.currentPattern!.margin.hasRight)
                {
                    distanceOfRightMargin = (1.0d - (double)containingPage.currentPattern.margin.right) * containingPage.Width;
                    Point mousePosRelativeToResizeBtn = e.GetCurrentPoint(btResize).Position;
                    if (Math.Abs(Left + Width - distanceOfRightMargin) < 25.0d && Math.Abs(mousePosRelativeToResizeBtn.X) < 30.0d)
                        snapToMargin = true;
                }

                this.Height = Math.Max(50, Math.Min(containingPage.Height - Top, oldHeight + currentPos.Y - mousePos.Value.Y));
                if (snapToMargin)
                    this.Width = Math.Max(50, Math.Min(containingPage.Width - Left, distanceOfRightMargin - Left));
                else
                    this.Width = Math.Max(50, Math.Min(containingPage.Width - Left, oldWidth + currentPos.X - mousePos.Value.X));
            }
        }

        private void StopResizeText(object sender, PointerRoutedEventArgs e)
        {
            mousePos = null;
            ((UIElement)sender).ReleasePointerCapture(e.Pointer);
            containingPage.undoRedoSystem.AddToUndoStack(new UndoResizeOnPageElement(this, oldWidth, oldHeight, containingPage.undoRedoSystem));
            oldWidth = -1d;
            oldHeight = -1d;
        }

        private void StartWriting(object sender, RoutedEventArgs e)
        {
            TextBoxGotFocus?.Invoke(this, new EventArgs());
        }

        private void StopWriting(object sender, RoutedEventArgs e)
        {
            TextBoxLostFocus?.Invoke(this, new EventArgs());
        }

        private void ReceivedTextInput(object sender, RoutedEventArgs e)
        {
            if (hasLoadedFromFile)
                hasBeenModifiedSinceSave = true;
            else
                hasLoadedFromFile = true;
        }
    }
}
