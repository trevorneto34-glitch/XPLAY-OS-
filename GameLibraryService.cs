using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Windows.Data.Json;
using Windows.Storage;
using Windows.Storage.Pickers;

namespace XPLAY_OS
{
    internal sealed class GameEntry
    {
        internal string Id { get; set; }
        internal string Name { get; set; }
        internal string ExecutablePath { get; set; }
        internal string AddedUtc { get; set; }
    }

    internal static class GameLibraryService
    {
        private const string GamesFolderName = "Games";
        private const string IndexFileName = "games.json";

        internal static async Task<GameEntry> ImportExecutableAsync()
        {
            var picker = new FileOpenPicker
            {
                ViewMode = PickerViewMode.List,
                SuggestedStartLocation = PickerLocationId.Downloads
            };
            picker.FileTypeFilter.Add(".exe");

            StorageFile selectedFile = await picker.PickSingleFileAsync();
            if (selectedFile == null)
                return null;

            StorageFolder gamesFolder = await ApplicationData.Current.LocalFolder
                .CreateFolderAsync(GamesFolderName, CreationCollisionOption.OpenIfExists);

            string id = Guid.NewGuid().ToString("N");
            StorageFolder gameFolder = await gamesFolder.CreateFolderAsync(id);
            StorageFile storedFile = await selectedFile.CopyAsync(
                gameFolder, selectedFile.Name, NameCollisionOption.GenerateUniqueName);

            var entry = new GameEntry
            {
                Id = id,
                Name = System.IO.Path.GetFileNameWithoutExtension(selectedFile.Name),
                ExecutablePath = storedFile.Path,
                AddedUtc = DateTimeOffset.UtcNow.ToString("o")
            };

            IList<GameEntry> entries = await GetGamesAsync();
            entries.Add(entry);
            await SaveGamesAsync(entries);
            return entry;
        }

        internal static async Task<IList<GameEntry>> GetGamesAsync()
        {
            var entries = new List<GameEntry>();
            StorageFile index = await GetIndexFileAsync(false);
            if (index == null)
                return entries;

            string json = await FileIO.ReadTextAsync(index);
            if (string.IsNullOrWhiteSpace(json))
                return entries;

            JsonArray array = JsonArray.Parse(json);
            foreach (IJsonValue value in array)
            {
                JsonObject item = value.GetObject();
                entries.Add(new GameEntry
                {
                    Id = item.GetNamedString("id", ""),
                    Name = item.GetNamedString("name", "Jogo"),
                    ExecutablePath = item.GetNamedString("executablePath", ""),
                    AddedUtc = item.GetNamedString("addedUtc", "")
                });
            }
            return entries;
        }

        private static async Task SaveGamesAsync(IList<GameEntry> entries)
        {
            var array = new JsonArray();
            foreach (GameEntry entry in entries)
            {
                var item = new JsonObject();
                item["id"] = JsonValue.CreateStringValue(entry.Id ?? "");
                item["name"] = JsonValue.CreateStringValue(entry.Name ?? "Jogo");
                item["executablePath"] = JsonValue.CreateStringValue(entry.ExecutablePath ?? "");
                item["addedUtc"] = JsonValue.CreateStringValue(entry.AddedUtc ?? "");
                array.Add(item);
            }

            StorageFile index = await GetIndexFileAsync(true);
            await FileIO.WriteTextAsync(index, array.Stringify());
        }

        private static async Task<StorageFile> GetIndexFileAsync(bool create)
        {
            StorageFolder local = ApplicationData.Current.LocalFolder;
            if (create)
                return await local.CreateFileAsync(IndexFileName, CreationCollisionOption.OpenIfExists);

            try
            {
                return await local.GetFileAsync(IndexFileName);
            }
            catch (System.IO.FileNotFoundException)
            {
                return null;
            }
        }
    }
}