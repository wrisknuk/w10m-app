using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Windows.Data.Json;
using Windows.Storage;
using Windows.Storage.Streams;
using Windows.System;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.Web.Http;

namespace StoreApp
{
    public sealed class StoreCategory
    {
        public string Id { get; set; }
        public string Name { get; set; }
    }

    public sealed class StoreItem
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string Category { get; set; }
        public string Platform { get; set; }
        public string Desc { get; set; }
        public string Method { get; set; }
        public string FileType { get; set; }
        public string DownloadUrl { get; set; }

        public string MetaLine
        {
            get
            {
                List<string> parts = new List<string>();
                if (!string.IsNullOrWhiteSpace(Category))
                {
                    parts.Add(Category);
                }
                if (!string.IsNullOrWhiteSpace(Platform))
                {
                    parts.Add(Platform);
                }
                if (!string.IsNullOrWhiteSpace(FileType))
                {
                    parts.Add(FileType.ToUpperInvariant());
                }
                return string.Join(" · ", parts);
            }
        }
    }

    public sealed partial class MainPage : Page
    {
        private const string StoreJsonUrl = "https://raw.githubusercontent.com/wrisknuk/wrisknuk_store/refs/heads/main/store.json";
        private readonly List<StoreCategory> _categories = new List<StoreCategory>();
        private readonly List<StoreItem> _allItems = new List<StoreItem>();
        private bool _updatingFilter;

        public MainPage()
        {
            InitializeComponent();
            Loaded += MainPage_Loaded;
        }

        private async void MainPage_Loaded(object sender, RoutedEventArgs e)
        {
            await LoadCatalogAsync();
        }

        private async void RefreshButton_Click(object sender, RoutedEventArgs e)
        {
            await LoadCatalogAsync();
        }

        private async Task LoadCatalogAsync()
        {
            StatusText.Text = "Обновление store.json...";

            try
            {
                using (HttpClient client = new HttpClient())
                {
                    string storeRaw = await client.GetStringAsync(BuildNoCacheUri(StoreJsonUrl));
                    JsonObject storeObj = JsonObject.Parse(storeRaw);

                    _categories.Clear();
                    if (storeObj.ContainsKey("categories") && storeObj["categories"].ValueType == JsonValueType.Array)
                    {
                        JsonArray categoriesArray = storeObj.GetNamedArray("categories");
                        foreach (IJsonValue entry in categoriesArray)
                        {
                            if (entry.ValueType != JsonValueType.Object)
                            {
                                continue;
                            }

                            JsonObject catObj = entry.GetObject();
                            _categories.Add(new StoreCategory
                            {
                                Id = GetJsonString(catObj, "id", "all"),
                                Name = GetJsonString(catObj, "name", "Все")
                            });
                        }
                    }

                    if (_categories.Count == 0)
                    {
                        _categories.Add(new StoreCategory { Id = "all", Name = "Все" });
                    }

                    _allItems.Clear();
                    if (storeObj.ContainsKey("apps") && storeObj["apps"].ValueType == JsonValueType.Array)
                    {
                        JsonArray appsArray = storeObj.GetNamedArray("apps");
                        foreach (IJsonValue entry in appsArray)
                        {
                            if (entry.ValueType != JsonValueType.Object)
                            {
                                continue;
                            }

                            JsonObject itemObj = entry.GetObject();
                            _allItems.Add(new StoreItem
                            {
                                Id = GetJsonString(itemObj, "id", string.Empty),
                                Name = GetJsonString(itemObj, "name", "Без названия"),
                                Category = GetJsonString(itemObj, "category", "other"),
                                Platform = GetJsonString(itemObj, "platform", string.Empty),
                                Desc = GetJsonString(itemObj, "desc", string.Empty),
                                Method = GetJsonString(itemObj, "method", string.Empty),
                                FileType = GetJsonString(itemObj, "fileType", "appx"),
                                DownloadUrl = GetJsonString(itemObj, "downloadUrl", string.Empty)
                            });
                        }
                    }

                    RebuildCategoryFilter();
                    ApplyFilter();
                    StatusText.Text = "Обновлено. Приложений в каталоге: " + _allItems.Count;
                }
            }
            catch (Exception ex)
            {
                StatusText.Text = "Ошибка загрузки каталога: " + ex.Message;
            }
        }

        private void RebuildCategoryFilter()
        {
            _updatingFilter = true;
            try
            {
                StoreCategory previous = CategoryFilterBox.SelectedItem as StoreCategory;
                string previousId = previous?.Id;

                CategoryFilterBox.ItemsSource = _categories.ToList();
                StoreCategory match = _categories.FirstOrDefault(
                    c => string.Equals(c.Id, previousId, StringComparison.OrdinalIgnoreCase));

                CategoryFilterBox.SelectedItem = match ?? _categories[0];
            }
            finally
            {
                _updatingFilter = false;
            }
        }

        private void CategoryFilterBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_updatingFilter)
            {
                return;
            }

            ApplyFilter();
        }

        private void ApplyFilter()
        {
            StoreCategory selected = CategoryFilterBox.SelectedItem as StoreCategory;
            if (selected == null || string.Equals(selected.Id, "all", StringComparison.OrdinalIgnoreCase))
            {
                AppsList.ItemsSource = _allItems.ToList();
            }
            else
            {
                AppsList.ItemsSource = _allItems
                    .Where(i => string.Equals(i.Category, selected.Id, StringComparison.OrdinalIgnoreCase))
                    .ToList();
            }
        }

        private async void DownloadButton_Click(object sender, RoutedEventArgs e)
        {
            Button button = sender as Button;
            StoreItem item = button?.Tag as StoreItem;
            if (item == null || string.IsNullOrWhiteSpace(item.DownloadUrl))
            {
                StatusText.Text = "Для этой записи не указана ссылка downloadUrl.";
                return;
            }

            button.IsEnabled = false;
            StatusText.Text = "Скачивание: " + item.Name + "...";

            try
            {
                Uri packageUri = new Uri(item.DownloadUrl);
                string fileName = Path.GetFileName(packageUri.LocalPath);
                if (string.IsNullOrWhiteSpace(fileName))
                {
                    string ext = string.IsNullOrWhiteSpace(item.FileType) ? "appx" : item.FileType.TrimStart('.');
                    fileName = (string.IsNullOrWhiteSpace(item.Id) ? "package" : item.Id) + "." + ext;
                }

                StorageFolder cacheFolder = ApplicationData.Current.LocalCacheFolder;
                StorageFile targetFile = await cacheFolder.CreateFileAsync(
                    fileName,
                    CreationCollisionOption.ReplaceExisting);

                using (HttpClient client = new HttpClient())
                {
                    IBuffer data = await client.GetBufferAsync(packageUri);
                    await FileIO.WriteBufferAsync(targetFile, data);
                }

                StatusText.Text = "Открытие файла: " + fileName;
                bool launched = await Launcher.LaunchFileAsync(targetFile);
                if (!launched)
                {
                    await Launcher.LaunchUriAsync(packageUri);
                }
            }
            catch (Exception ex)
            {
                StatusText.Text = "Ошибка скачивания: " + ex.Message;
            }
            finally
            {
                button.IsEnabled = true;
            }
        }

        private static Uri BuildNoCacheUri(string url)
        {
            string separator = url.Contains("?") ? "&" : "?";
            return new Uri(url + separator + "t=" + DateTimeOffset.UtcNow.ToUnixTimeSeconds());
        }

        private static string GetJsonString(JsonObject obj, string key, string fallback)
        {
            if (obj.ContainsKey(key) && obj[key].ValueType == JsonValueType.String)
            {
                return obj.GetNamedString(key);
            }

            return fallback;
        }
    }
}
