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
        internal string GameDirectoryPath { get; set; }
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

            StorageFolder sourceFolder = await selectedFile.GetParentAsync();
            if (sourceFolder == null)
                throw new InvalidOperationException(
                    "Não foi possível acessar a pasta que contém o executável.");

            StorageFolder gamesFolder = await ApplicationData.Current.LocalFolder
                .CreateFolderAsync(GamesFolderName, CreationCollisionOption.OpenIfExists);

            string id = Guid.NewGuid().ToString("N");
            StorageFolder gameFolder = await gamesFolder.CreateFolderAsync(id);
            StorageFile storedExecutable = await CopyFolderContentsAsync(
                sourceFolder, gameFolder, selectedFile.Path);

            if (storedExecutable == null)
                throw new InvalidOperationException(
                    "O executável selecionado não foi encontrado na cópia da pasta.");

            var entry = new GameEntry
            {
                Id = id,
                Name = System.IO.Path.GetFileNameWithoutExtension(selectedFile.Name),
                ExecutablePath = storedExecutable.Path,
                GameDirectoryPath = gameFolder.Path,
                AddedUtc = DateTimeOffset.UtcNow.ToString("o")
            };

            IList<GameEntry> entries = await GetGamesAsync();
            entries.Add(entry);
            await SaveGamesAsync(entries);
            return entry;
        }

        // Copy the complete directory tree beside the selected EXE. Games
        // commonly need sibling DLLs, engine folders and data files at launch.
        private static async Task<StorageFile> CopyFolderContentsAsync(
            StorageFolder source,
            StorageFolder destination,
            string selectedSourcePath)
        {
            StorageFile selectedCopy = null;
            IReadOnlyList<IStorageItem> items = await source.GetItemsAsync();

            foreach (IStorageItem item in items)
            {
                StorageFolder sourceSubfolder = item as StorageFolder;
                if (sourceSubfolder != null)
                {
                    StorageFolder destinationSubfolder = await destination.CreateFolderAsync(
                        sourceSubfolder.Name, CreationCollisionOption.OpenIfExists);
                    StorageFile nestedCopy = await CopyFolderContentsAsync(
                        sourceSubfolder, destinationSubfolder, selectedSourcePath);
                    if (nestedCopy != null)
                        selectedCopy = nestedCopy;
                    continue;
                }

                StorageFile sourceFile = item as StorageFile;
                if (sourceFile == null)
                    continue;

                StorageFile copiedFile = await sourceFile.CopyAsync(
                    destination, sourceFile.Name, NameCollisionOption.GenerateUniqueName);

                if (string.Equals(sourceFile.Path, selectedSourcePath,
                    StringComparison.OrdinalIgnoreCase))
                    selectedCopy = copiedFile;
            }

            return selectedCopy;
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
                    GameDirectoryPath = item.GetNamedString("gameDirectoryPath", ""),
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
                item["gameDirectoryPath"] = JsonValue.CreateStringValue(entry.GameDirectoryPath ?? "");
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