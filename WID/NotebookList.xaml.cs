using Microsoft.Graphics.Canvas.UI.Xaml;
using Shared;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Text.Json;
using System.Threading.Tasks;
using Windows.Foundation;
using Windows.Foundation.Collections;
using Windows.Gaming.Input.ForceFeedback;
using Windows.Storage;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;
using Windows.UI.Xaml.Data;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Media.Animation;
using Windows.UI.Xaml.Navigation;

// The Blank Page item template is documented at https://go.microsoft.com/fwlink/?LinkId=234238

namespace WID
{
    /// <summary>
    /// An empty page that can be used on its own or navigated to within a Frame.
    /// </summary>
    public sealed partial class NotebookList : Page
    {
        public StorageFolder notes = ApplicationData.Current.LocalFolder;
        private FlyoutBase? currentFlyout;
        private Frame? mainFrame;

        private LoadedNotebooks? userNotebooks;
        private int numberOfFolders;
        private int noteCounter = 0;
        private List<NotebookPage> templates = new List<NotebookPage>();

        private double minThumbWidth, maxThumbWidth;

        public NotebookList()
        {
            InitializeComponent();
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);

            App.AppSettings.GetHomescreenThumbnailSizeAllowedWidths(out minThumbWidth, out maxThumbWidth);

            if (e.Parameter is FolderNavigationData folderInfo)
            {
                this.mainFrame = folderInfo.mainFrame;
                if (folderInfo.folder is not null)
                {
                    btBack.Visibility = Visibility.Visible;
                    this.notes = folderInfo.folder;
                }
                else
                    notes = ApplicationData.Current.LocalFolder;
                _ = LoadNotebooks();
            }
            else if (e.Parameter is LoadedNotebooks notebookData)
            {
                this.notes = notebookData.notesFolder;
                this.mainFrame = notebookData.mainFrame;
                this.userNotebooks = notebookData;
                numberOfFolders = 0;
                while (numberOfFolders < notebookData.notebooks.Count && notebookData.notebooks[numberOfFolders].notebook.isFolder)
                    ++numberOfFolders;

                foreach (NotebookData data in this.userNotebooks.notebooks)
                {
                    gvNotebooks.Items.Add(data.notebook);
                }
            }
            if (notes.Path != ApplicationData.Current.LocalFolder.Path)
                tbCurrentFolder.Text = notes.Name;
        }

        private void ResizeMenuElements(object sender, SizeChangedEventArgs e)
        {
            if (gvNotebooks.ItemsPanelRoot is ItemsWrapGrid panel)
            {

                int columns = Math.Max(1, (int)(e.NewSize.Width / minThumbWidth));

                double itemWidth = e.NewSize.Width / columns;

                itemWidth = Math.Max(minThumbWidth, Math.Min(maxThumbWidth, itemWidth));

                panel.ItemWidth = itemWidth;
                panel.ItemHeight = double.NaN;
            }
        }

        private async Task LoadNotebooks()
        {
            gvNotebooks.Items.Clear();

            IReadOnlyList<StorageFolder> folders = await notes.GetFoldersAsync();
            List<MenuElement> organizationFolders = new List<MenuElement>();
            List<MenuElement> notebooks = new List<MenuElement>();
            foreach (StorageFolder folder in folders)
            {
                if (folder.Name.EndsWith(".notebook"))
                    notebooks.Add(new MenuElement(folder.Name[..(folder.Name.Length - 9)], false));
                else
                    organizationFolders.Add(new MenuElement(folder.Name, true));
            }
            for (int i = 0; i < organizationFolders.Count; ++i)
            {
                gvNotebooks.Items.Add(organizationFolders[i]);
            }
            for (int i = 0; i < notebooks.Count; ++i)
            {
                gvNotebooks.Items.Add(notebooks[i]);
            }
        }

        private void FileOptionsFlyoutOpened(object sender, object e)
        {
            currentFlyout = (FlyoutBase)sender;
        }

        private void FileOptionsFlyoutClosed(object sender, object e)
        {
            currentFlyout = null;
        }

        private async void CreateNewNotebook(object sender, Windows.UI.Xaml.RoutedEventArgs e)
        {
            CreateNewNotebookOptions options = new CreateNewNotebookOptions();

            ContentDialog dialog = new ContentDialog
            {
                Title = Loc.GetLocalizedString("NotebookListCreateNewNotebookTitle"),
                Content = options,
                PrimaryButtonText = Loc.GetLocalizedString("NotebookListCreateNewElementCreate"),
                CloseButtonText = Loc.GetLocalizedString("NotebookListCreateNewElementCancel"),
                DefaultButton = ContentDialogButton.Primary,
            };

            ContentDialogResult res = await dialog.ShowAsync();

            if (res == ContentDialogResult.None)
                return;
            else if (res == ContentDialogResult.Primary && options.notebookName == string.Empty)
            {
                ContentDialog dialogNoName = new ContentDialog
                {
                    Title = Loc.GetLocalizedString("NotebookListCreateNewElementNoNameTitle"),
                    Content = Loc.GetLocalizedString("NotebookListCreateNewNotebookNoNameContent"),
                    PrimaryButtonText = Loc.GetLocalizedString("NotebookListCreateNewElementOk"),
                    DefaultButton = ContentDialogButton.Primary,
                };
                await dialogNoName.ShowAsync();
                return;
            }

            try
            {
                StorageFolder newNotebook = await notes.CreateFolderAsync(options.notebookName + ".notebook", CreationCollisionOption.FailIfExists);
                StorageFile file = await newNotebook.CreateFileAsync("config.json", CreationCollisionOption.ReplaceExisting);
                NotebookConfig config = new NotebookConfig(
                    NotebookUpgrader.latestVersion,
                    new System.Collections.ObjectModel.ObservableCollection<PageConfig>(),
                    -1,
                    new List<int>(),
                    new LastNotebookState(),
                    -1,
                    new List<int>(),
                    new DefaultTemplate(options.chosenPattern),
                    -1,
                    new List<int>(),
                    options.chosenInkLanguage
                    );
                await config.SerializeToFile(file);
                await LoadNotebooks();
                //gvNotebooks.Items.Add(new MenuElement(newNotebook.DisplayName[..(newNotebook.DisplayName.Length - 9)], false));
            }
            catch
            {
                ContentDialog dialogFailed = new ContentDialog
                {
                    Title = Loc.GetLocalizedString("NotebookListCreateNewNotebookAlreadyExistsTitle"),
                    Content = Loc.GetLocalizedString("NotebookListCreateNewNotebookAlreadyExistsContent"),
                    PrimaryButtonText = Loc.GetLocalizedString("NotebookListCreateNewElementOk"),
                    DefaultButton = ContentDialogButton.Primary,
                };
                await dialogFailed.ShowAsync();
            }
        }

        private async void CreateNewFolder(object sender, Windows.UI.Xaml.RoutedEventArgs e)
        {
            TextBox txtbox = new TextBox
            {
                PlaceholderText = Loc.GetLocalizedString("NotebookListCreateNewFolderInputPlaceholder"),
                AcceptsReturn = false,
            };

            ContentDialog dialog = new ContentDialog
            {
                Title = Loc.GetLocalizedString("NotebookListCreateNewFolderTitle"),
                Content = txtbox,
                PrimaryButtonText = Loc.GetLocalizedString("NotebookListCreateNewElementCreate"),
                CloseButtonText = Loc.GetLocalizedString("NotebookListCreateNewElementCancel"),
                DefaultButton = ContentDialogButton.Primary,
            };

            ContentDialogResult res = await dialog.ShowAsync();

            if (res == ContentDialogResult.None)
                return;
            else if (res == ContentDialogResult.Primary && txtbox.Text == string.Empty)
            {
                ContentDialog dialogNoName = new ContentDialog
                {
                    Title = Loc.GetLocalizedString("NotebookListCreateNewElementNoNameTitle"),
                    Content = Loc.GetLocalizedString("NotebookListCreateNewFolderNoNameContent"),
                    PrimaryButtonText = Loc.GetLocalizedString("NotebookListCreateNewElementOk"),
                    DefaultButton = ContentDialogButton.Primary,
                };
                await dialogNoName.ShowAsync();
                return;
            }
            else if (res == ContentDialogResult.Primary && txtbox.Text.EndsWith(".notebook"))
            {
                ContentDialog dialogInvalidEnding = new ContentDialog
                {
                    Title = Loc.GetLocalizedString("NotebookListCreateNewFolderInvalidNameTitle"),
                    Content = Loc.GetLocalizedString("NotebookListCreateNewFolderInvalidNameContent"),
                    PrimaryButtonText = Loc.GetLocalizedString("NotebookListCreateNewElementOk"),
                    DefaultButton = ContentDialogButton.Primary,
                };
                await dialogInvalidEnding.ShowAsync();
                return;
            }

            try
            {
                StorageFolder newFolder = await notes.CreateFolderAsync(txtbox.Text, CreationCollisionOption.FailIfExists);
                await LoadNotebooks();
                //gvNotebooks.Items.Add(new MenuElement(newFolder.Name, true));
            }
            catch
            {
                ContentDialog dialogFailed = new ContentDialog
                {
                    Title = Loc.GetLocalizedString("NotebookListCreateNewFolderAlreadyExistsTitle"),
                    Content = Loc.GetLocalizedString("NotebookListCreateNewFolderAlreadyExistsContent"),
                    PrimaryButtonText = Loc.GetLocalizedString("NotebookListCreateNewElementOk"),
                    DefaultButton = ContentDialogButton.Primary,
                };
                await dialogFailed.ShowAsync();
            }
        }

        private async void RenameItem(object sender, RoutedEventArgs e)
        {
            currentFlyout?.Hide();

            Button btSender = (Button)sender;

            if (btSender.DataContext is MenuElement element)
            {
                TextBox txtbox = new TextBox
                {
                    PlaceholderText = Loc.GetLocalizedString("NotebookListRenameItemPlaceholder"),
                    AcceptsReturn = false,
                };

                ContentDialog dialog = new ContentDialog
                {
                    Title = Loc.GetLocalizedString("NotebookListRename" + (element.isFolder ? "Folder" : "File") + "Title"),
                    Content = txtbox,
                    PrimaryButtonText = Loc.GetLocalizedString("NotebookListRenameMenuItem"),
                    CloseButtonText = Loc.GetLocalizedString("NotebookListRenameItemCancel"),
                    DefaultButton = ContentDialogButton.Primary,
                };

                ContentDialogResult res = await dialog.ShowAsync();

                if (res == ContentDialogResult.None)
                    return;
                else if (res == ContentDialogResult.Primary && txtbox.Text == element.itemName)
                {
                    ContentDialog dialogNoName = new ContentDialog
                    {
                        Title = Loc.GetLocalizedString("NotebookListRenameItemSameNameTitle"),
                        Content = Loc.GetLocalizedString("NotebookListRenameItemSameNameContent"),
                        PrimaryButtonText = Loc.GetLocalizedString("NotebookListRenameItemOk"),
                        DefaultButton = ContentDialogButton.Primary,
                    };
                    await dialogNoName.ShowAsync();
                    return;
                }
                else if (res == ContentDialogResult.Primary && txtbox.Text.EndsWith(".notebook"))
                {
                    ContentDialog dialogInvalidEnding = new ContentDialog
                    {
                        Title = Loc.GetLocalizedString("NotebookListRenameItemInvalidNameTitle"),
                        Content = Loc.GetLocalizedString("NotebookListRenameItemInvalidNameContent"),
                        PrimaryButtonText = Loc.GetLocalizedString("NotebookListRenameItemOk"),
                        DefaultButton = ContentDialogButton.Primary,
                    };
                    await dialogInvalidEnding.ShowAsync();
                    return;
                }

                try
                {
                    await (await notes.GetFolderAsync(element.itemName + (element.isFolder ? "" : ".notebook"))).RenameAsync(txtbox.Text + (element.isFolder ? "" : ".notebook"));
                    await LoadNotebooks();
                    //element.itemName = txtbox.Text;
                }
                catch
                {
                    ContentDialog dialogFailed = new ContentDialog
                    {
                        Title = Loc.GetLocalizedString("NotebookListRename" + (element.isFolder ? "Folder" : "File") + "FailTitle"),
                        Content = Loc.GetLocalizedString("NotebookListRename" + (element.isFolder ? "Folder" : "File") + "FailContent"),
                        PrimaryButtonText = Loc.GetLocalizedString("NotebookListRenameItemOk"),
                        DefaultButton = ContentDialogButton.Primary,
                    };
                    await dialogFailed.ShowAsync();
                }
            }
        }

        private async void DeleteItem(object sender, RoutedEventArgs e)
        {
            currentFlyout?.Hide();

            Button btSender = (Button)sender;

            if (btSender.DataContext is MenuElement element)
            {
                ContentDialog dialog = new ContentDialog
                {
                    Title = Loc.GetLocalizedString("NotebookListDelete" + (element.isFolder ? "Folder" : "File") + "Title").Replace("<itemName>", element.itemName.Replace(".notebook", "")),
                    Content = Loc.GetLocalizedString("NotebookListDeleteItemContent"),
                    PrimaryButtonText = Loc.GetLocalizedString("NotebookListDeleteMenuItem"),
                    CloseButtonText = Loc.GetLocalizedString("NotebookListDeleteMenuItemCancel"),
                    DefaultButton = ContentDialogButton.Primary,
                };

                ContentDialogResult res = await dialog.ShowAsync();

                if (res == ContentDialogResult.None)
                    return;

                try
                {
                    await (await notes.GetFolderAsync(element.itemName + (element.isFolder ? "" : ".notebook"))).DeleteAsync();
                    await LoadNotebooks();
                    //gvNotebooks.Items.Remove(element);
                }
                catch
                {
                    ContentDialog dialogFailed = new ContentDialog
                    {
                        Title = Loc.GetLocalizedString("NotebookListDelete" + (element.isFolder ? "Folder" : "File") + "FailedTitle"),
                        Content = Loc.GetLocalizedString("NotebookListDeleteItemFailedContent"),
                        PrimaryButtonText = Loc.GetLocalizedString("NotebookListDeleteItemOk"),
                        DefaultButton = ContentDialogButton.Primary,
                    };
                    await dialogFailed.ShowAsync();
                }
            }
        }

        private async void OpenNotebook(object sender, ItemClickEventArgs e)
        {
            MenuElement item = (MenuElement)e.ClickedItem;
            if (item.isFolder)
                Frame.Navigate(
                    typeof(NotebookList),
                    new FolderNavigationData(await notes.GetFolderAsync(item.itemName), mainFrame!),
                    new SlideNavigationTransitionInfo()
                    {
                        Effect = SlideNavigationTransitionEffect.FromRight
                    });
            else
            {
                GridViewItem gvItem = (GridViewItem)((GridView)sender).ContainerFromItem(e.ClickedItem);
                FrameworkElement root = (FrameworkElement)gvItem.ContentTemplateRoot;
                NotebookPage origin = (NotebookPage)root.FindName("npPagePreview");

                //ConnectedAnimationService.GetForCurrentView().PrepareToAnimate(new BasicConnectedAnimationConfiguration());
                ConnectedAnimationService.GetForCurrentView().PrepareToAnimate("OpenNotebook", origin).Configuration = new BasicConnectedAnimationConfiguration();

                mainFrame!.Navigate(
                    typeof(CanvasPage),
                    await notes.GetFolderAsync(item.itemName + ".notebook"),
                    new DrillInNavigationTransitionInfo()
                    );
            }
        }

        private void GoBackFolder(object sender, RoutedEventArgs e)
        {
            if (Frame.CanGoBack)
                Frame.GoBack();
        }

        private async void LoadPagePreview(object sender, RoutedEventArgs e)
        {
            NotebookPage preview = (NotebookPage)sender;
            preview.inkPres.InputDeviceTypes = Windows.UI.Core.CoreInputDeviceTypes.None;
            if (userNotebooks is null)
            {
                try
                {
                    StorageFolder configDir = await notes.GetFolderAsync(((MenuElement)preview.DataContext).itemName + ".notebook");
                    NotebookConfig? config;
                    config = await NotebookConfig.DeserializeFile(configDir);
                    if (config is not null)
                        await preview.LoadLastPageFromConfig(config, configDir);
                }
                catch { }
            }
            else
            {
                int currentIndex = numberOfFolders + noteCounter;
                NotebookData currentData = userNotebooks.notebooks[currentIndex];
                preview.inkPres.StrokeContainer = currentData.ink;
                if (currentData.bg is not null)
                    preview.LoadBackground(currentData.bg!);
                else
                {
                    preview.Width = currentData.width;
                    preview.Height = currentData.height;
                    preview.templateCanvas = currentData.pattern;
                    templates.Add(preview);
                }

                ++noteCounter;

                if (currentIndex == (await notes.GetFoldersAsync()).Count - 1) // Free userNoteboos so that it's only used once, on load
                    this.userNotebooks = null;
            }
        }
    }

    public class FolderNavigationData
    {
        public StorageFolder? folder { get; private set; }
        public Frame mainFrame { get; private set; }

        public FolderNavigationData(StorageFolder? folder, Frame mainFrame)
        {
            this.folder = folder;
            this.mainFrame = mainFrame;
        }
    }
}