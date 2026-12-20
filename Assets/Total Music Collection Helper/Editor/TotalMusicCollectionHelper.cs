using UnityEngine;
using UnityEditor;
using System.Collections.Generic;
using System.Linq;
using System.IO;

public class TotalMusicCollectionHelper : EditorWindow
{
    private List<MusicTrack> allTracks = new List<MusicTrack>();
    private List<MusicTrack> filteredTracks = new List<MusicTrack>();
    private Vector2 scrollPosition;
    private Vector2 categoryScrollPos;
    private string searchQuery = "";
    private string selectedCategory = "";
    private string selectedSetting = "";
    private string selectedMood = "";
    private float playbackVolume = 0.7f;
    private bool isPlaying = false;
    private AudioSource playbackSource;
    private AudioClip currentClip;
    private MusicTrack currentTrack;
    private bool isPaused = false;
    private bool loopPlayback = false;
    private bool autoPlayNext = false;
    private bool shuffle = false;
    private int lastCols = 1;
    private float lastRowHeight = 1f;
    private bool showOnlyLoops = false;
    private bool showOnlyNonLoops = false;
    private bool showOnlyFavorites = false;

    private enum SortMode { Category, Name, Duration }
    private SortMode sortMode = SortMode.Category;
    private bool sortAscending = true;
    private static readonly string[] SortModeLabels = { "Category", "Name", "Duration" };

    private HashSet<string> allCategories = new HashSet<string>();
    private Dictionary<string, int> categoryCounts = new Dictionary<string, int>();
    private string[] cachedSortedCategories = new string[0];
    private Dictionary<string, int> settingCounts = new Dictionary<string, int>();
    private string[] cachedSortedSettings = new string[0];
    private Dictionary<string, int> moodCounts = new Dictionary<string, int>();
    private string[] cachedSortedMoods = new string[0];
    // Preferred display order for the Setting facet (world / aesthetic).
    private static readonly string[] SettingOrder = { "Fantasy", "Space", "Cyber", "Medieval", "Horror", "Retro", "Nature", "Cartoon", "80s", "Modern" };
    // Preferred display order for the Mood facet (emotional tone).
    private static readonly string[] MoodOrder = { "Happy", "Playful", "Calm", "Peaceful", "Sad", "Melancholic", "Nostalgic", "Romantic", "Dreamy", "Epic", "Triumphant", "Uplifting", "Energetic", "Tense", "Dramatic", "Dark", "Scary", "Aggressive", "Mysterious", "Solemn" };
    private HashSet<string> favorites = new HashSet<string>();
    private const string FavoritesPrefKey = "TotalMusicCollection_Favorites";
    private const string VolumePrefKey = "TotalMusicCollection_Volume";
    private const string FolderPrefKey = "TotalMusicCollection_Folder";
    private const string CompactListPrefKey = "TotalMusicCollection_CompactList";
    private const string DefaultMusicFolder = "Assets/Total Music Collection";
    private bool compactList = false;
    private bool showInfo = false;
    private Vector2 infoScroll;
    private string readmeText;
    private bool readmeLoaded;
    // Asset-relative path to the music folder (user can move/rename it).
    private string musicFolder = DefaultMusicFolder;
    private string scanError = "";
    private GUIStyle cachedCatStyle;
    private GUIStyle cachedAllStyle;
    private GUIStyle cachedPlayStyle;
    private GUIStyle cachedProgressLabelStyle;
    private GUIStyle cachedTimeLabelStyle;
    private GUIStyle cachedTrackCountStyle;
    private GUIStyle cachedTrackNameStyle;
    private GUIStyle cachedTrackCatStyle;
    private GUIStyle cachedTrackExtraStyle;
    private GUIStyle cachedFavStyle;
    private GUIStyle cachedStopStyle;
    private GUIStyle cachedLoopBadgeStyle;
    private GUIStyle cachedSearchPlaceholderStyle;
    private GUIStyle cachedListNameStyle;
    private GUIContent cachedProjectLabel;
    private GUIContent cachedRevealLabel;
    private float lastRepaintTime;

    [MenuItem("Tools/Total Music Collection Helper")]
    public static void ShowWindow()
    {
        var window = GetWindow<TotalMusicCollectionHelper>("Total Music Collection Helper");
        window.minSize = new Vector2(900, 600);
    }

    private void OnEnable()
    {
        LoadFavorites();
        playbackVolume = Mathf.Clamp01(EditorPrefs.GetFloat(VolumePrefKey, 0.7f));
        musicFolder = EditorPrefs.GetString(FolderPrefKey, DefaultMusicFolder);
        compactList = EditorPrefs.GetBool(CompactListPrefKey, false);
        ScanMusicCollection();
    }

    private void OnDestroy()
    {
        SaveFavorites();
        EditorPrefs.SetFloat(VolumePrefKey, playbackVolume);
        StopPlayback();
    }

    private void LoadFavorites()
    {
        favorites.Clear();
        string pref = EditorPrefs.GetString(FavoritesPrefKey, "");
        if (!string.IsNullOrEmpty(pref))
        {
            string[] items = pref.Split('|');
            foreach (string item in items)
            {
                if (!string.IsNullOrEmpty(item))
                    favorites.Add(item);
            }
        }
    }

    private void SaveFavorites()
    {
        string pref = string.Join("|", favorites.ToArray());
        EditorPrefs.SetString(FavoritesPrefKey, pref);
    }

    private void ToggleFavorite(string assetPath)
    {
        if (favorites.Contains(assetPath))
            favorites.Remove(assetPath);
        else
            favorites.Add(assetPath);
        SaveFavorites();
    }

    private bool IsFavorite(string assetPath)
    {
        return favorites.Contains(assetPath);
    }

    private void ScanMusicCollection()
    {
        allTracks.Clear();
        allCategories.Clear();
        categoryCounts.Clear();
        settingCounts.Clear();
        moodCounts.Clear();
        scanError = "";

        // Resolve the folder: remembered path -> default -> auto-detect by name.
        string resolved = ResolveMusicFolder();
        if (resolved == null)
        {
            scanError = "Music folder not found.\nExpected \"" + musicFolder +
                        "\". If you moved or renamed it, pick it with Browse below, or try Auto-detect.";
            cachedSortedCategories = new string[0];
            cachedSortedSettings = new string[0];
            cachedSortedMoods = new string[0];
            filteredTracks = new List<MusicTrack>();
            return;
        }

        musicFolder = resolved;
        EditorPrefs.SetString(FolderPrefKey, musicFolder);

        string fullPath = ToAbsolute(musicFolder);

        string[] audioFiles = Directory.GetFiles(fullPath, "*.*", SearchOption.AllDirectories)
            .Where(f => f.EndsWith(".mp3") || f.EndsWith(".wav") || f.EndsWith(".ogg") || f.EndsWith(".aif") || f.EndsWith(".aiff"))
            .ToArray();

        foreach (string filePath in audioFiles)
        {
            string assetPath = MakeRelativePath(Path.Combine(Application.dataPath, ".."), filePath).Replace("\\", "/");
            AudioImporter importer = AssetImporter.GetAtPath(assetPath) as AudioImporter;

            if (importer == null) continue;

            MusicTrack track = new MusicTrack();
            track.assetPath = assetPath;
            track.fileName = Path.GetFileNameWithoutExtension(filePath);
            track.fileExtension = Path.GetExtension(filePath).ToLower();
            track.isLooped = track.fileName.ToLower().Contains("loop");
            track.isShort = track.fileName.ToLower().Contains("short");

            string relativePath = MakeRelativePath(fullPath, filePath).Replace("\\", "/");
            string folderStructure = Path.GetDirectoryName(relativePath);

            // Skip tracks living in a folder whose name contains "kit" (e.g. sample/example kits).
            if (IsInKitFolder(folderStructure))
                continue;

            track.classifyFromPath(folderStructure, track.fileName);

            allTracks.Add(track);

            foreach (string cat in track.categories)
            {
                allCategories.Add(cat);
                if (categoryCounts.ContainsKey(cat))
                    categoryCounts[cat]++;
                else
                    categoryCounts[cat] = 1;
            }

            foreach (string set in track.settings)
            {
                if (settingCounts.ContainsKey(set))
                    settingCounts[set]++;
                else
                    settingCounts[set] = 1;
            }

            foreach (string mood in track.moods)
            {
                if (moodCounts.ContainsKey(mood))
                    moodCounts[mood]++;
                else
                    moodCounts[mood] = 1;
            }
        }

        cachedSortedCategories = allCategories.OrderBy(c => c).ToArray();
        // Keep the curated order, but only show facet values actually present.
        cachedSortedSettings = SettingOrder.Where(s => settingCounts.ContainsKey(s)).ToArray();
        cachedSortedMoods = MoodOrder.Where(m => moodCounts.ContainsKey(m)).ToArray();

        if (allTracks.Count == 0)
            scanError = "Folder \"" + musicFolder + "\" contains no audio files (.mp3/.wav/.ogg/.aif).";

        ApplyFilters();
    }

    // --- Music folder resolution -------------------------------------------------

    // True if any folder segment of the path contains the word "kit" (e.g. "Rock Track Kit #1").
    private static bool IsInKitFolder(string folderPath)
    {
        if (string.IsNullOrEmpty(folderPath))
            return false;

        string[] parts = folderPath.Replace("\\", "/").Split('/');
        foreach (string part in parts)
        {
            foreach (string word in part.ToLower().Split(' ', '_', '-'))
            {
                if (word == "kit" || word == "kits")
                    return true;
            }
        }
        return false;
    }

    private static string ToAbsolute(string assetRelative)
    {
        return Path.Combine(Application.dataPath, "..", assetRelative);
    }

    private static bool FolderExists(string assetRelative)
    {
        return !string.IsNullOrEmpty(assetRelative) && Directory.Exists(ToAbsolute(assetRelative));
    }

    // Returns a valid asset-relative folder, or null if nothing usable was found.
    private string ResolveMusicFolder()
    {
        if (FolderExists(musicFolder))
            return musicFolder;

        if (FolderExists(DefaultMusicFolder))
            return DefaultMusicFolder;

        // Auto-detect: a folder named like the default, anywhere under Assets.
        return FindFolderByName("Total Music Collection");
    }

    private string FindFolderByName(string folderName)
    {
        try
        {
            string[] dirs = Directory.GetDirectories(Application.dataPath, "*", SearchOption.AllDirectories);
            foreach (string dir in dirs)
            {
                if (string.Equals(Path.GetFileName(dir), folderName, System.StringComparison.OrdinalIgnoreCase))
                    return MakeRelativePath(Path.Combine(Application.dataPath, ".."), dir).Replace("\\", "/");
            }
        }
        catch { }
        return null;
    }

    // Opens a folder picker and adopts the chosen folder if it lives inside Assets.
    private void BrowseForMusicFolder()
    {
        string start = FolderExists(musicFolder) ? ToAbsolute(musicFolder) : Application.dataPath;
        string chosen = EditorUtility.OpenFolderPanel("Select the music folder", start, "");
        if (string.IsNullOrEmpty(chosen))
            return;

        string rel = MakeRelativePath(Path.Combine(Application.dataPath, ".."), chosen).Replace("\\", "/");
        if (!rel.StartsWith("Assets/") && rel != "Assets")
        {
            EditorUtility.DisplayDialog("Invalid folder",
                "The folder must be inside this project's Assets folder.\n\nPicked: " + chosen, "OK");
            return;
        }

        musicFolder = rel;
        EditorPrefs.SetString(FolderPrefKey, musicFolder);
        ScanMusicCollection();
    }

    // Path.GetRelativePath is .NET Standard 2.1+ (Unity 2021+). This works on the
    // .NET Standard 2.0 / 4.x runtime used by Unity 2019.4 as well.
    private static string MakeRelativePath(string basePath, string fullPath)
    {
        basePath = Path.GetFullPath(basePath);
        fullPath = Path.GetFullPath(fullPath);

        if (!basePath.EndsWith(Path.DirectorySeparatorChar.ToString()) &&
            !basePath.EndsWith(Path.AltDirectorySeparatorChar.ToString()))
        {
            basePath += Path.DirectorySeparatorChar;
        }

        System.Uri baseUri = new System.Uri(basePath);
        System.Uri fullUri = new System.Uri(fullPath);
        string rel = System.Uri.UnescapeDataString(baseUri.MakeRelativeUri(fullUri).ToString());
        return rel.Replace('/', Path.DirectorySeparatorChar);
    }

    private float GetLength(MusicTrack track)
    {
        AudioClip clip = GetClip(track);
        return clip != null ? clip.length : 0f;
    }

    private void SortTracks()
    {
        switch (sortMode)
        {
            case SortMode.Name:
                filteredTracks.Sort((a, b) =>
                    string.Compare(a.fileName, b.fileName, System.StringComparison.OrdinalIgnoreCase));
                break;

            case SortMode.Duration:
                // Needs clip lengths; GetLength loads + caches each clip lazily.
                filteredTracks.Sort((a, b) => GetLength(a).CompareTo(GetLength(b)));
                break;

            default: // Category, then name
                filteredTracks.Sort((a, b) =>
                {
                    int catCompare = string.Compare(a.primaryCategory, b.primaryCategory, System.StringComparison.OrdinalIgnoreCase);
                    if (catCompare != 0) return catCompare;
                    return string.Compare(a.fileName, b.fileName, System.StringComparison.OrdinalIgnoreCase);
                });
                break;
        }

        if (!sortAscending)
            filteredTracks.Reverse();
    }

    private void ApplyFilters()
    {
        // Split the query into keywords (by comma / whitespace / semicolon). A track
        // matches if ANY keyword is found, so adding more keywords broadens the result
        // instead of returning nothing (e.g. "Battle, Combat" -> battle OR combat).
        string[] searchTokens = null;
        if (!string.IsNullOrEmpty(searchQuery))
        {
            searchTokens = searchQuery.ToLower().Split(
                new[] { ',', ';', ' ', '\t', '\n' }, System.StringSplitOptions.RemoveEmptyEntries);
            if (searchTokens.Length == 0)
                searchTokens = null;
        }

        filteredTracks = allTracks.Where(track =>
        {
            if (!string.IsNullOrEmpty(selectedCategory) && !track.categories.Contains(selectedCategory))
                return false;

            if (!string.IsNullOrEmpty(selectedSetting) && !track.settings.Contains(selectedSetting))
                return false;

            if (!string.IsNullOrEmpty(selectedMood) && !track.moods.Contains(selectedMood))
                return false;

            if (showOnlyLoops && !track.isLooped)
                return false;

            if (showOnlyNonLoops && track.isLooped)
                return false;

            if (showOnlyFavorites && !favorites.Contains(track.assetPath))
                return false;

            if (searchTokens != null)
            {
                string blob = GetSearchBlob(track);
                bool any = false;
                for (int i = 0; i < searchTokens.Length; i++)
                {
                    if (blob.Contains(searchTokens[i]))
                    {
                        any = true;
                        break;
                    }
                }
                if (!any) return false;
            }

            return true;
        }).ToList();

        SortTracks();
    }

    // Lazily built, lowercased haystack of every searchable field for a track.
    private static string GetSearchBlob(MusicTrack track)
    {
        if (track.searchBlob == null)
        {
            string s = track.fileName + " " +
                       track.primaryCategory + " " +
                       track.subGenre + " " +
                       string.Join(" ", track.categories.ToArray()) + " " +
                       string.Join(" ", track.settings.ToArray()) + " " +
                       string.Join(" ", track.moods.ToArray()) + " " +
                       track.folderName + " " +
                       track.collectionName;
            track.searchBlob = s.ToLower();
        }
        return track.searchBlob;
    }

    private void OnGUI()
    {
        if (allTracks.Count == 0)
        {
            DrawFolderSetup();
            return;
        }

        DrawHeader();
        if (showInfo)
        {
            DrawInfoPanel();
            return;
        }
        DrawCategoryButtons();
        DrawSettingButtons();
        DrawMoodButtons();
        DrawSearchBar();
        EditorGUILayout.Space(6);
        DrawFilterToggles();
        DrawTrackGrid();
        DrawPlayerBar();
        DrawStatusBar();
    }

    private void DrawHeader()
    {
        EditorGUILayout.BeginHorizontal(EditorStyles.helpBox);

        if (cachedTrackCountStyle == null)
        {
            cachedTrackCountStyle = new GUIStyle(EditorStyles.label);
            cachedTrackCountStyle.alignment = TextAnchor.MiddleRight;
        }

        EditorGUILayout.LabelField("Tracks: " + allTracks.Count + " | Filtered: " + filteredTracks.Count, cachedTrackCountStyle);

        GUILayout.FlexibleSpace();

        // View mode toggle: Grid <-> List.
        EditorGUI.BeginChangeCheck();
        bool gridSel = GUILayout.Toggle(!compactList, new GUIContent("Grid", "Card grid view"), EditorStyles.miniButtonLeft, GUILayout.Width(46), GUILayout.Height(22));
        bool listSel = GUILayout.Toggle(compactList, new GUIContent("List", "Compact list view"), EditorStyles.miniButtonRight, GUILayout.Width(46), GUILayout.Height(22));
        if (EditorGUI.EndChangeCheck())
        {
            if (gridSel && compactList) compactList = false;
            else if (listSel && !compactList) compactList = true;
            EditorPrefs.SetBool(CompactListPrefKey, compactList);
        }

        GUILayout.Space(8);

        showInfo = GUILayout.Toggle(showInfo, new GUIContent("Info", "Show help & info"), EditorStyles.miniButton, GUILayout.Width(46), GUILayout.Height(22));

        if (GUILayout.Button(new GUIContent("Folder...", "Current: " + musicFolder + "\nClick to choose a different folder"),
                GUILayout.Width(70), GUILayout.Height(22)))
            BrowseForMusicFolder();

        if (GUILayout.Button("Refresh", GUILayout.Width(70), GUILayout.Height(22)))
            ScanMusicCollection();

        EditorGUILayout.EndHorizontal();
    }

    private void DrawInfoPanel()
    {
        EnsureInfoStyles();

        if (!readmeLoaded)
        {
            readmeText = LoadReadmeText();
            readmeLoaded = true;
        }

        infoScroll = EditorGUILayout.BeginScrollView(infoScroll);
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);

        if (string.IsNullOrEmpty(readmeText))
        {
            EditorGUILayout.LabelField("README.md was not found next to the tool.", infoBodyStyle);
        }
        else
        {
            RenderMarkdown(readmeText);
        }

        EditorGUILayout.Space(8);
        if (GUILayout.Button("Close", GUILayout.Height(26)))
            showInfo = false;

        EditorGUILayout.EndVertical();
        EditorGUILayout.EndScrollView();
    }

    // Loads README.md sitting in the same folder as this script (follows it if moved).
    private string LoadReadmeText()
    {
        MonoScript ms = MonoScript.FromScriptableObject(this);
        if (ms != null)
        {
            string scriptPath = AssetDatabase.GetAssetPath(ms);
            if (!string.IsNullOrEmpty(scriptPath))
            {
                string dir = Path.GetDirectoryName(scriptPath).Replace("\\", "/");
                string readmePath = dir + "/README.md";
                TextAsset ta = AssetDatabase.LoadAssetAtPath<TextAsset>(readmePath);
                if (ta != null)
                    return ta.text;
            }
        }
        return null;
    }

    private void RenderMarkdown(string text)
    {
        string[] lines = text.Replace("\r\n", "\n").Split('\n');
        foreach (string raw in lines)
        {
            string line = raw.Replace("**", "").Replace("`", "").TrimEnd();

            if (line.Trim() == "---" || line.Trim().Length == 0)
            {
                EditorGUILayout.Space(4);
                continue;
            }

            if (line.StartsWith("### "))
            {
                EditorGUILayout.Space(4);
                EditorGUILayout.LabelField(line.Substring(4), infoH3Style);
            }
            else if (line.StartsWith("## "))
            {
                EditorGUILayout.Space(6);
                EditorGUILayout.LabelField(line.Substring(3), infoH2Style);
            }
            else if (line.StartsWith("# "))
            {
                EditorGUILayout.LabelField(line.Substring(2), infoH1Style);
            }
            else if (line.StartsWith("- "))
            {
                EditorGUILayout.LabelField("    - " + line.Substring(2), infoBodyStyle);
            }
            else
            {
                EditorGUILayout.LabelField(line, infoBodyStyle);
            }
        }
    }

    private GUIStyle infoH1Style;
    private GUIStyle infoH2Style;
    private GUIStyle infoH3Style;
    private GUIStyle infoBodyStyle;

    private void EnsureInfoStyles()
    {
        if (infoBodyStyle != null)
            return;

        infoBodyStyle = new GUIStyle(EditorStyles.label) { wordWrap = true, richText = false };
        infoH1Style = new GUIStyle(EditorStyles.boldLabel) { fontSize = 15, wordWrap = true };
        infoH2Style = new GUIStyle(EditorStyles.boldLabel) { fontSize = 13, wordWrap = true };
        infoH3Style = new GUIStyle(EditorStyles.boldLabel) { fontSize = 12, wordWrap = true };
    }

    // Shown when no tracks are loaded: explain + offer folder picking / auto-detect.
    private void DrawFolderSetup()
    {
        EditorGUILayout.Space(20);

        string message = string.IsNullOrEmpty(scanError)
            ? "Scanning music collection..."
            : scanError;
        MessageType type = string.IsNullOrEmpty(scanError) ? MessageType.Info : MessageType.Warning;
        EditorGUILayout.HelpBox(message, type);

        EditorGUILayout.Space(6);
        EditorGUILayout.LabelField("Current folder:", musicFolder, EditorStyles.wordWrappedMiniLabel);

        EditorGUILayout.Space(6);
        EditorGUILayout.BeginHorizontal();

        if (GUILayout.Button("Browse...", GUILayout.Height(28)))
            BrowseForMusicFolder();

        if (GUILayout.Button("Auto-detect", GUILayout.Height(28)))
        {
            string found = FindFolderByName("Total Music Collection");
            if (found != null)
            {
                musicFolder = found;
                EditorPrefs.SetString(FolderPrefKey, musicFolder);
            }
            ScanMusicCollection();
        }

        if (GUILayout.Button("Rescan", GUILayout.Height(28)))
            ScanMusicCollection();

        EditorGUILayout.EndHorizontal();
    }

    private void DrawCategoryButtons()
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("Categories", EditorStyles.boldLabel, GUILayout.Height(18));

        float availableWidth = position.width - 30f;
        float buttonHeight = 32f;
        float spacing = 4f;
        float buttonWidth = 140f;

        int cols = Mathf.Max(2, Mathf.FloorToInt(availableWidth / (buttonWidth + spacing)));
        int totalItems = cachedSortedCategories.Length + 1;
        int rows = Mathf.CeilToInt(totalItems / (float)cols);
        float contentHeight = rows * (buttonHeight + spacing) + 6f;

        // Shrink to fit the content, but cap the visible area and scroll beyond the cap
        // (there can be many categories). Leave room for a scrollbar when capped.
        const float maxVisible = 200f;
        bool needsScroll = contentHeight > maxVisible;
        float viewWidth = needsScroll ? availableWidth - 16f : availableWidth;
        if (needsScroll)
        {
            cols = Mathf.Max(2, Mathf.FloorToInt(viewWidth / (buttonWidth + spacing)));
            rows = Mathf.CeilToInt(totalItems / (float)cols);
            contentHeight = rows * (buttonHeight + spacing) + 6f;
        }

        Rect scrollRect = EditorGUILayout.GetControlRect(false, Mathf.Min(contentHeight, maxVisible));
        categoryScrollPos = GUI.BeginScrollView(scrollRect, categoryScrollPos, new Rect(0, 0, viewWidth, contentHeight));

        bool isAllSelected = string.IsNullOrEmpty(selectedCategory);

        if (cachedAllStyle == null)
        {
            cachedAllStyle = new GUIStyle(GUI.skin.button);
            cachedAllStyle.fontSize = 12;
            cachedAllStyle.fontStyle = FontStyle.Bold;
            cachedAllStyle.alignment = TextAnchor.MiddleCenter;
            cachedAllStyle.wordWrap = false;
            cachedAllStyle.padding = new RectOffset(6, 6, 4, 4);
        }

        if (isAllSelected)
        {
            cachedAllStyle.normal.textColor = new Color(0.9f, 0.8f, 0.1f);
        }
        else
        {
            cachedAllStyle.normal.textColor = EditorGUIUtility.isProSkin ? Color.white * 0.85f : Color.black * 0.85f;
        }

        Rect allRect = new Rect(0, 0, buttonWidth, buttonHeight);
        if (GUI.Button(allRect, "All (" + allTracks.Count + ")", cachedAllStyle))
        {
            selectedCategory = "";
            ApplyFilters();
        }

        if (cachedCatStyle == null)
        {
            cachedCatStyle = new GUIStyle(GUI.skin.button);
            cachedCatStyle.fontSize = 12;
            cachedCatStyle.fontStyle = FontStyle.Bold;
            cachedCatStyle.alignment = TextAnchor.MiddleCenter;
            cachedCatStyle.wordWrap = false;
            cachedCatStyle.padding = new RectOffset(6, 6, 4, 4);
        }

        for (int i = 0; i < cachedSortedCategories.Length; i++)
        {
            int itemIndex = i + 1;
            int col = itemIndex % cols;
            int row = itemIndex / cols;

            float x = col * (buttonWidth + spacing);
            float y = row * (buttonHeight + spacing);

            string category = cachedSortedCategories[i];
            int count = categoryCounts.ContainsKey(category) ? categoryCounts[category] : 0;
            bool isSelected = selectedCategory == category;

            Rect buttonRect = new Rect(x, y, buttonWidth, buttonHeight);

            if (isSelected)
            {
                cachedCatStyle.normal.textColor = new Color(0.9f, 0.8f, 0.1f);
            }
            else
            {
                cachedCatStyle.normal.textColor = EditorGUIUtility.isProSkin ? Color.white * 0.85f : Color.black * 0.85f;
            }

            if (GUI.Button(buttonRect, category + " (" + count + ")", cachedCatStyle))
            {
                selectedCategory = selectedCategory == category ? "" : category;
                ApplyFilters();
            }
        }

        GUI.EndScrollView();
        EditorGUILayout.EndVertical();
    }

    private void DrawSettingButtons()
    {
        DrawFacetRow("Setting", cachedSortedSettings, settingCounts, ref selectedSetting);
    }

    private void DrawMoodButtons()
    {
        DrawFacetRow("Mood", cachedSortedMoods, moodCounts, ref selectedMood);
    }

    // Shared toggle-button row for a single-select facet (no "All" button -> click the
    // selected value again to clear). Uses 'ref' to update the selection immediately.
    private void DrawFacetRow(string title, string[] values, Dictionary<string, int> counts, ref string selected)
    {
        if (values.Length == 0)
            return;

        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField(title, EditorStyles.boldLabel, GUILayout.Height(18));

        float spacing = 4f;
        float buttonHeight = 26f;
        float buttonWidth = 130f;
        float availableWidth = position.width - 30f;

        int cols = Mathf.Max(2, Mathf.FloorToInt(availableWidth / (buttonWidth + spacing)));
        int rows = Mathf.CeilToInt(values.Length / (float)cols);
        float contentHeight = rows * (buttonHeight + spacing);

        Rect area = EditorGUILayout.GetControlRect(false, contentHeight);

        // Reuse the category button style (created in DrawCategoryButtons, which runs first).
        if (cachedCatStyle == null)
        {
            cachedCatStyle = new GUIStyle(GUI.skin.button);
            cachedCatStyle.fontSize = 12;
            cachedCatStyle.fontStyle = FontStyle.Bold;
            cachedCatStyle.alignment = TextAnchor.MiddleCenter;
            cachedCatStyle.wordWrap = false;
            cachedCatStyle.padding = new RectOffset(6, 6, 4, 4);
        }

        Color selColor = new Color(0.9f, 0.8f, 0.1f);
        Color normColor = EditorGUIUtility.isProSkin ? Color.white * 0.85f : Color.black * 0.85f;

        for (int i = 0; i < values.Length; i++)
        {
            int col = i % cols;
            int row = i / cols;

            float x = area.x + col * (buttonWidth + spacing);
            float y = area.y + row * (buttonHeight + spacing);

            string value = values[i];
            int count = counts.ContainsKey(value) ? counts[value] : 0;

            cachedCatStyle.normal.textColor = selected == value ? selColor : normColor;

            Rect buttonRect = new Rect(x, y, buttonWidth, buttonHeight);
            if (GUI.Button(buttonRect, value + " (" + count + ")", cachedCatStyle))
            {
                selected = selected == value ? "" : value;
                ApplyFilters();
            }
        }

        EditorGUILayout.EndVertical();
    }

    private void DrawFilterToggles()
    {
        EditorGUILayout.BeginHorizontal(EditorStyles.helpBox);

        EditorGUI.BeginChangeCheck();
        showOnlyLoops = GUILayout.Toggle(showOnlyLoops, "Loops Only", EditorStyles.miniButtonLeft, GUILayout.Width(100));
        if (showOnlyLoops) showOnlyNonLoops = false;

        showOnlyNonLoops = GUILayout.Toggle(showOnlyNonLoops, "Non-Loops", EditorStyles.miniButtonMid, GUILayout.Width(100));
        if (showOnlyNonLoops) showOnlyLoops = false;

        showOnlyFavorites = GUILayout.Toggle(showOnlyFavorites, "Favorites", EditorStyles.miniButtonRight, GUILayout.Width(100));

        if (EditorGUI.EndChangeCheck())
            ApplyFilters();

        GUILayout.FlexibleSpace();

        EditorGUILayout.LabelField("Sort by:", GUILayout.Width(48));

        EditorGUI.BeginChangeCheck();
        sortMode = (SortMode)EditorGUILayout.Popup((int)sortMode, SortModeLabels, GUILayout.Width(90));

        // Ascending / descending toggle (up / down arrow).
        if (GUILayout.Button(sortAscending ? "\u25B2" : "\u25BC", EditorStyles.miniButton, GUILayout.Width(24)))
            sortAscending = !sortAscending;

        if (EditorGUI.EndChangeCheck())
            SortTracks();

        GUILayout.Space(10);

        EditorGUILayout.LabelField("Showing " + filteredTracks.Count + " of " + allTracks.Count + " tracks",
            EditorStyles.miniLabel);

        EditorGUILayout.EndHorizontal();
    }

    private void DrawSearchBar()
    {
        EditorGUILayout.BeginHorizontal(EditorStyles.helpBox);

        EditorGUILayout.LabelField("Search:", GUILayout.Width(55));

        EditorGUI.BeginChangeCheck();
        GUI.SetNextControlName("SearchField");
        searchQuery = EditorGUILayout.TextField(searchQuery, GUILayout.Height(22));

        if (EditorGUI.EndChangeCheck())
            ApplyFilters();

        // Placeholder hint shown only while empty and unfocused (disappears on click).
        Rect fieldRect = GUILayoutUtility.GetLastRect();
        if (Event.current.type == EventType.Repaint &&
            string.IsNullOrEmpty(searchQuery) &&
            GUI.GetNameOfFocusedControl() != "SearchField")
        {
            if (cachedSearchPlaceholderStyle == null)
            {
                cachedSearchPlaceholderStyle = new GUIStyle(EditorStyles.label);
                cachedSearchPlaceholderStyle.fontStyle = FontStyle.Italic;
                cachedSearchPlaceholderStyle.alignment = TextAnchor.MiddleLeft;
                cachedSearchPlaceholderStyle.normal.textColor = Color.gray;
            }
            Rect hintRect = new Rect(fieldRect.x + 4f, fieldRect.y, fieldRect.width - 8f, fieldRect.height);
            GUI.Label(hintRect, "Search by name, category, mood, setting or pack...", cachedSearchPlaceholderStyle);
        }

        if (!string.IsNullOrEmpty(searchQuery))
        {
            if (GUILayout.Button("X", GUILayout.Width(22), GUILayout.Height(22)))
            {
                searchQuery = "";
                ApplyFilters();
            }
        }

        EditorGUILayout.EndHorizontal();
    }

    private void DrawTrackGrid()
    {
        scrollPosition = EditorGUILayout.BeginScrollView(scrollPosition);

        if (filteredTracks.Count == 0)
        {
            EditorGUILayout.Space(20);
            EditorGUILayout.HelpBox("No tracks match your filters. Try adjusting your search.", MessageType.Info);
        }
        else if (compactList)
        {
            DrawTrackListRows();
        }
        else
        {
            DrawTrackRows();
        }

        EditorGUILayout.EndScrollView();
    }

    private void DrawTrackListRows()
    {
        float rowHeight = 22f;
        lastCols = 1;
        lastRowHeight = rowHeight;

        float viewTop = scrollPosition.y - rowHeight;
        float viewBottom = scrollPosition.y + position.height + rowHeight;

        for (int i = 0; i < filteredTracks.Count; i++)
        {
            float rowTop = i * rowHeight;
            if (rowTop + rowHeight < viewTop || rowTop > viewBottom)
            {
                GUILayout.Space(rowHeight);
                continue;
            }
            DrawTrackListRow(filteredTracks[i]);
        }
    }

    private void DrawTrackListRow(MusicTrack track)
    {
        AudioClip clip = GetClip(track);
        bool isActive = clip != null && isPlaying && currentClip == clip;
        bool isCurrent = isPlaying && currentTrack == track;

        EditorGUILayout.BeginHorizontal(GUILayout.Height(20));

        // Favorite star
        bool fav = IsFavorite(track.assetPath);
        if (cachedFavStyle == null)
        {
            cachedFavStyle = new GUIStyle(EditorStyles.label);
            cachedFavStyle.fontSize = 16;
            cachedFavStyle.alignment = TextAnchor.MiddleCenter;
            cachedFavStyle.fixedWidth = 20;
        }
        cachedFavStyle.normal.textColor = fav ? new Color(1f, 0.85f, 0.1f) : Color.gray;
        if (GUILayout.Button(fav ? "\u2605" : "\u2606", cachedFavStyle, GUILayout.Width(20), GUILayout.Height(18)))
            ToggleFavorite(track.assetPath);

        // Loop slot (fixed width so columns stay aligned)
        if (track.isLooped)
        {
            if (cachedLoopBadgeStyle == null)
            {
                cachedLoopBadgeStyle = new GUIStyle(EditorStyles.label);
                cachedLoopBadgeStyle.fontSize = 13;
                cachedLoopBadgeStyle.alignment = TextAnchor.MiddleCenter;
                cachedLoopBadgeStyle.normal.textColor = new Color(0.3f, 0.75f, 0.9f);
            }
            GUILayout.Label(new GUIContent("\u21BB", "Loop track"), cachedLoopBadgeStyle, GUILayout.Width(14), GUILayout.Height(18));
        }
        else
        {
            GUILayout.Space(14);
        }

        // Name (expands), highlighted when current
        if (cachedListNameStyle == null)
        {
            cachedListNameStyle = new GUIStyle(EditorStyles.label);
            cachedListNameStyle.alignment = TextAnchor.MiddleLeft;
            cachedListNameStyle.clipping = TextClipping.Clip;
        }
        cachedListNameStyle.normal.textColor = isCurrent
            ? (isPaused ? new Color(1f, 0.75f, 0.3f) : new Color(0.3f, 0.85f, 0.4f))
            : (EditorGUIUtility.isProSkin ? Color.white * 0.9f : Color.black * 0.9f);
        cachedListNameStyle.fontStyle = isCurrent ? FontStyle.Bold : FontStyle.Normal;
        EditorGUILayout.LabelField(track.fileName, cachedListNameStyle, GUILayout.Height(18), GUILayout.ExpandWidth(true));

        // Category
        if (cachedTrackCatStyle == null)
        {
            cachedTrackCatStyle = new GUIStyle(EditorStyles.miniLabel);
            cachedTrackCatStyle.wordWrap = true;
            cachedTrackCatStyle.clipping = TextClipping.Clip;
            cachedTrackCatStyle.normal.textColor = Color.gray;
            cachedTrackCatStyle.fixedHeight = 14;
        }
        EditorGUILayout.LabelField(track.primaryCategory, cachedTrackCatStyle, GUILayout.Width(150), GUILayout.Height(18));

        // Duration
        if (cachedTimeLabelStyle == null)
        {
            cachedTimeLabelStyle = new GUIStyle(EditorStyles.miniLabel);
            cachedTimeLabelStyle.alignment = TextAnchor.MiddleCenter;
            cachedTimeLabelStyle.normal.textColor = Color.gray;
        }
        string dur = clip != null ? FormatTime(clip.length) : "--:--";
        EditorGUILayout.LabelField(dur, cachedTimeLabelStyle, GUILayout.Width(46), GUILayout.Height(18));

        // Play / Pause / Resume
        string playLabel = isActive ? (isPaused ? "Resume" : "Pause") : "Play";
        if (GUILayout.Button(playLabel, EditorStyles.miniButton, GUILayout.Width(58), GUILayout.Height(18)))
        {
            if (clip != null)
            {
                if (isActive)
                {
                    if (isPaused) ResumePlayback(); else PausePlayback();
                }
                else
                {
                    PlayClip(clip, track);
                }
            }
        }

        if (cachedProjectLabel == null)
            cachedProjectLabel = new GUIContent("In Project", "Show in Project window");
        if (cachedRevealLabel == null)
            cachedRevealLabel = new GUIContent("In Explorer", "Reveal in Explorer");

        if (GUILayout.Button(cachedProjectLabel, EditorStyles.miniButton, GUILayout.Width(72), GUILayout.Height(18)))
        {
            Object asset = AssetDatabase.LoadAssetAtPath<Object>(track.assetPath);
            if (asset != null)
            {
                Selection.activeObject = asset;
                EditorUtility.FocusProjectWindow();
                EditorGUIUtility.PingObject(asset);
            }
        }

        if (GUILayout.Button(cachedRevealLabel, EditorStyles.miniButton, GUILayout.Width(78), GUILayout.Height(18)))
        {
            EditorUtility.RevealInFinder(track.assetPath);
        }

        EditorGUILayout.EndHorizontal();
        GUILayout.Space(2);
    }

    private void DrawTrackRows()
    {
        float cardHeight = 190f;
        float spacing = 4f;

        // Up to 8 columns on a wide/fullscreen window, fewer as the window narrows.
        int cols = Mathf.Clamp(Mathf.FloorToInt(position.width / 180f), 1, 8);

        // Derive the card width so the row exactly fills the available space instead
        // of using a fixed width (which clipped when the margin estimate was off).
        // The subtraction leaves room for each card's helpBox margins + spacing.
        float availableWidth = position.width - 24f;
        float cardWidth = Mathf.Floor(availableWidth / cols) - 12f;
        if (cardWidth < 120f) cardWidth = 120f;

        int rows = Mathf.CeilToInt(filteredTracks.Count / (float)cols);

        float rowHeight = cardHeight + spacing;
        // Remember the current layout so "Locate" can map a track to a scroll offset.
        lastCols = cols;
        lastRowHeight = rowHeight;
        // Only lay out rows that are within (or near) the visible scroll viewport.
        // position.height over-estimates the viewport (it includes the headers above
        // the grid), so we err on the side of drawing a few extra rows.
        float viewTop = scrollPosition.y - rowHeight;
        float viewBottom = scrollPosition.y + position.height + rowHeight;

        for (int row = 0; row < rows; row++)
        {
            float rowTop = row * rowHeight;

            if (rowTop + rowHeight < viewTop || rowTop > viewBottom)
            {
                // Off-screen: reserve the space so the scrollbar stays correct,
                // but skip all the per-card work.
                GUILayout.Space(rowHeight);
                continue;
            }

            EditorGUILayout.BeginHorizontal();

            for (int col = 0; col < cols; col++)
            {
                int index = row * cols + col;
                if (index < filteredTracks.Count)
                {
                    DrawTrackCard(filteredTracks[index], cardWidth, cardHeight);
                }
                else
                {
                    GUILayout.Space(cardWidth);
                }

                if (col < cols - 1 && index < filteredTracks.Count)
                {
                    GUILayout.Space(spacing);
                }
            }

            EditorGUILayout.EndHorizontal();
            GUILayout.Space(spacing);
        }
    }

    private void DrawTrackCard(MusicTrack track, float cardWidth, float cardHeight)
    {
        // Tint the card background while this track is the active one.
        bool isCurrent = isPlaying && currentTrack == track;
        Color prevBg = GUI.backgroundColor;
        if (isCurrent)
            GUI.backgroundColor = isPaused ? new Color(1f, 0.75f, 0.3f) : new Color(0.45f, 1f, 0.55f);

        EditorGUILayout.BeginVertical(EditorStyles.helpBox, GUILayout.Width(cardWidth), GUILayout.Height(cardHeight), GUILayout.MaxHeight(cardHeight), GUILayout.ExpandHeight(false));

        GUI.backgroundColor = prevBg;

        EditorGUILayout.BeginHorizontal(GUILayout.Width(cardWidth), GUILayout.Height(48));

        if (cachedTrackNameStyle == null)
        {
            cachedTrackNameStyle = new GUIStyle(EditorStyles.label);
            cachedTrackNameStyle.wordWrap = true;
            cachedTrackNameStyle.fontStyle = FontStyle.Bold;
            cachedTrackNameStyle.fontSize = 12;
            cachedTrackNameStyle.clipping = TextClipping.Clip;
            cachedTrackNameStyle.alignment = TextAnchor.UpperLeft;
        }

        bool fav = IsFavorite(track.assetPath);
        string favIcon = fav ? "\u2605" : "\u2606";

        if (cachedFavStyle == null)
        {
            cachedFavStyle = new GUIStyle(EditorStyles.label);
            cachedFavStyle.fontSize = 16;
            cachedFavStyle.alignment = TextAnchor.MiddleCenter;
            cachedFavStyle.fixedWidth = 20;
        }
        cachedFavStyle.normal.textColor = fav ? new Color(1f, 0.85f, 0.1f) : Color.gray;

        if (GUILayout.Button(favIcon, cachedFavStyle, GUILayout.Width(20), GUILayout.Height(20)))
        {
            ToggleFavorite(track.assetPath);
        }

        if (track.isLooped)
        {
            if (cachedLoopBadgeStyle == null)
            {
                cachedLoopBadgeStyle = new GUIStyle(EditorStyles.label);
                cachedLoopBadgeStyle.fontSize = 14;
                cachedLoopBadgeStyle.alignment = TextAnchor.MiddleCenter;
                cachedLoopBadgeStyle.normal.textColor = new Color(0.3f, 0.75f, 0.9f);
            }
            GUILayout.Label(new GUIContent("\u21BB", "Loop track"), cachedLoopBadgeStyle, GUILayout.Width(16), GUILayout.Height(20));
        }

        float nameWidth = cardWidth - 32f - (track.isLooped ? 18f : 0f);
        if (track.cachedDisplayName == null || track.cachedNameWidth != nameWidth)
        {
            track.cachedDisplayName = TruncateToHeight(track.fileName, cachedTrackNameStyle, nameWidth, 48f);
            track.cachedNameWidth = nameWidth;
        }
        EditorGUILayout.LabelField(track.cachedDisplayName, cachedTrackNameStyle, GUILayout.Width(nameWidth), GUILayout.Height(48), GUILayout.MaxHeight(48));

        EditorGUILayout.EndHorizontal();

        GUILayout.Space(2);

        if (cachedTrackCatStyle == null)
        {
            cachedTrackCatStyle = new GUIStyle(EditorStyles.miniLabel);
            cachedTrackCatStyle.wordWrap = true;
            cachedTrackCatStyle.clipping = TextClipping.Clip;
            cachedTrackCatStyle.normal.textColor = Color.gray;
            cachedTrackCatStyle.fixedHeight = 14;
        }

        string catDisplay = track.primaryCategory;
        if (!string.IsNullOrEmpty(track.subGenre) && track.subGenre != track.primaryCategory)
            catDisplay += " | " + track.subGenre;

        EditorGUILayout.LabelField(catDisplay, cachedTrackCatStyle, GUILayout.Width(cardWidth - 12f), GUILayout.Height(14), GUILayout.MaxHeight(14));

        if (track.categories.Count > 1)
        {
            string extraCats = string.Join(", ", track.categories.Where(c => c != track.primaryCategory).ToArray());

            if (cachedTrackExtraStyle == null)
            {
                cachedTrackExtraStyle = new GUIStyle(EditorStyles.miniLabel);
                cachedTrackExtraStyle.wordWrap = true;
                cachedTrackExtraStyle.clipping = TextClipping.Clip;
                cachedTrackExtraStyle.normal.textColor = new Color(0.8f, 0.6f, 0.2f);
                cachedTrackExtraStyle.fixedHeight = 14;
            }
            EditorGUILayout.LabelField(extraCats, cachedTrackExtraStyle, GUILayout.Width(cardWidth - 12f), GUILayout.Height(14), GUILayout.MaxHeight(14));
        }
        else
        {
            // Reserve the same vertical space so every card has an identical layout/footprint.
            GUILayout.Space(14);
        }

        GUILayout.FlexibleSpace();

        AudioClip clip = GetClip(track);

        EditorGUILayout.BeginHorizontal();

        Color playBtnColor = Color.white;
        if (clip != null)
        {
            bool isThisPlaying = isPlaying && currentClip == clip;
            playBtnColor = isThisPlaying ? new Color(0.2f, 0.8f, 0.3f) : Color.white;
        }

        if (cachedPlayStyle == null)
        {
            cachedPlayStyle = new GUIStyle(GUI.skin.button);
            cachedPlayStyle.fontSize = 10;
            cachedPlayStyle.fontStyle = FontStyle.Bold;
            cachedPlayStyle.alignment = TextAnchor.MiddleCenter;
            cachedPlayStyle.padding = new RectOffset(6, 6, 2, 2);
        }
        cachedPlayStyle.normal.textColor = playBtnColor;

        bool isActive = clip != null && isPlaying && currentClip == clip;
        string playLabel = isActive ? (isPaused ? "Resume" : "Pause") : "Play";

        if (GUILayout.Button(playLabel, cachedPlayStyle, GUILayout.Width(60), GUILayout.Height(20)))
        {
            if (clip != null)
            {
                if (isActive)
                {
                    if (isPaused)
                        ResumePlayback();
                    else
                        PausePlayback();
                }
                else
                {
                    PlayClip(clip, track);
                }
            }
        }

        if (cachedStopStyle == null)
        {
            cachedStopStyle = new GUIStyle(GUI.skin.button);
            cachedStopStyle.fontSize = 10;
            cachedStopStyle.fontStyle = FontStyle.Bold;
            cachedStopStyle.alignment = TextAnchor.MiddleCenter;
            cachedStopStyle.padding = new RectOffset(4, 4, 2, 2);
        }

        using (new EditorGUI.DisabledScope(!isActive))
        {
            if (GUILayout.Button("Stop", cachedStopStyle, GUILayout.Width(40), GUILayout.Height(20)))
            {
                StopPlayback();
            }
        }

        GUILayout.FlexibleSpace();

        EditorGUILayout.EndHorizontal();

        GUILayout.Space(2);

        if (cachedProgressLabelStyle == null)
        {
            cachedProgressLabelStyle = new GUIStyle(EditorStyles.miniLabel);
            cachedProgressLabelStyle.alignment = TextAnchor.MiddleCenter;
            cachedProgressLabelStyle.normal.textColor = Color.white;
        }

        if (cachedTimeLabelStyle == null)
        {
            cachedTimeLabelStyle = new GUIStyle(EditorStyles.miniLabel);
            cachedTimeLabelStyle.alignment = TextAnchor.MiddleCenter;
            cachedTimeLabelStyle.normal.textColor = Color.gray;
        }

        Rect timeRect = EditorGUILayout.GetControlRect(GUILayout.Height(14), GUILayout.ExpandWidth(true));

        // Track background is always drawn so every card shows a progress bar.
        EditorGUI.DrawRect(timeRect, new Color(0.2f, 0.2f, 0.2f));

        if (clip != null)
        {
            float elapsed = isActive && playbackSource != null ? playbackSource.time : 0f;
            float progress = Mathf.Clamp01(elapsed / clip.length);

            EditorGUI.DrawRect(new Rect(timeRect.x, timeRect.y, timeRect.width * progress, timeRect.height), new Color(0.2f, 0.7f, 0.3f));

            string timeStr = FormatTime(elapsed) + " / " + FormatTime(clip.length);
            EditorGUI.LabelField(timeRect, timeStr, isActive ? cachedProgressLabelStyle : cachedTimeLabelStyle);

            if (timeRect.Contains(Event.current.mousePosition) && Event.current.type == EventType.MouseDown && Event.current.button == 0)
            {
                float clickProgress = (Event.current.mousePosition.x - timeRect.x) / timeRect.width;
                clickProgress = Mathf.Clamp01(clickProgress);

                if (isActive && playbackSource != null)
                {
                    playbackSource.time = clickProgress * clip.length;
                }
                else
                {
                    PlayClip(clip, track);
                    if (playbackSource != null)
                        playbackSource.time = clickProgress * clip.length;
                }
                Event.current.Use();
            }
        }
        else
        {
            EditorGUI.LabelField(timeRect, "00:00 / 00:00", cachedTimeLabelStyle);
        }

        if (cachedProjectLabel == null)
            cachedProjectLabel = new GUIContent("In Project", "Show in Project window");
        if (cachedRevealLabel == null)
            cachedRevealLabel = new GUIContent("In Explorer", "Reveal in Explorer");

        EditorGUILayout.BeginHorizontal();

        if (GUILayout.Button(cachedProjectLabel, EditorStyles.miniButton, GUILayout.Height(18), GUILayout.ExpandWidth(true)))
        {
            Object asset = AssetDatabase.LoadAssetAtPath<Object>(track.assetPath);
            if (asset != null)
            {
                // Bring the Project window to the front first, otherwise the ping is
                // hidden behind this (possibly maximized) window and looks like nothing
                // happened.
                Selection.activeObject = asset;
                EditorUtility.FocusProjectWindow();
                EditorGUIUtility.PingObject(asset);
            }
        }

        if (GUILayout.Button(cachedRevealLabel, EditorStyles.miniButton, GUILayout.Height(18), GUILayout.ExpandWidth(true)))
        {
            // Opens the system file browser with the file selected; leaves this window open.
            EditorUtility.RevealInFinder(track.assetPath);
        }

        EditorGUILayout.EndHorizontal();

        EditorGUILayout.EndVertical();
    }

    private AudioClip GetClip(MusicTrack track)
    {
        if (!track.clipLoaded)
        {
            track.cachedClip = AssetDatabase.LoadAssetAtPath<AudioClip>(track.assetPath);
            track.clipLoaded = true;
        }
        return track.cachedClip;
    }

    private void PlayClip(AudioClip clip, MusicTrack track)
    {
        StopPlayback();

        GameObject playerObj = new GameObject("MusicPlayer_" + clip.name);
        playerObj.hideFlags = HideFlags.HideInHierarchy;
        playbackSource = playerObj.AddComponent<AudioSource>();
        playbackSource.clip = clip;
        playbackSource.volume = playbackVolume;
        // Loop preview: auto-enable for tracks with "loop" in the name so the seam
        // can be evaluated; the player bar exposes a manual override. In auto-next
        // mode looping would block advancing, so it's suppressed there.
        loopPlayback = track.isLooped && !autoPlayNext;
        playbackSource.loop = loopPlayback;
        playbackSource.Play();
        currentClip = clip;
        currentTrack = track;
        isPlaying = true;
        isPaused = false;

        Undo.RegisterCreatedObjectUndo(playerObj, "Create Music Player");
    }

    private void PlayNext()
    {
        if (filteredTracks.Count == 0)
        {
            StopPlayback();
            return;
        }

        int current = currentTrack != null ? filteredTracks.IndexOf(currentTrack) : -1;
        int next;

        if (shuffle && filteredTracks.Count > 1)
        {
            do { next = Random.Range(0, filteredTracks.Count); }
            while (next == current);
        }
        else
        {
            // Wrap around so continuous playback keeps cycling the current list.
            next = (current + 1) % filteredTracks.Count;
        }

        MusicTrack track = filteredTracks[next];
        AudioClip clip = GetClip(track);
        if (clip != null)
        {
            PlayClip(clip, track);
            ScrollToCurrent();
        }
        else
        {
            StopPlayback();
        }
    }

    private void PlayPrev()
    {
        if (filteredTracks.Count == 0)
        {
            StopPlayback();
            return;
        }

        int current = currentTrack != null ? filteredTracks.IndexOf(currentTrack) : -1;
        int prev;

        if (shuffle && filteredTracks.Count > 1)
        {
            do { prev = Random.Range(0, filteredTracks.Count); }
            while (prev == current);
        }
        else
        {
            prev = current <= 0 ? filteredTracks.Count - 1 : current - 1;
        }

        MusicTrack track = filteredTracks[prev];
        AudioClip clip = GetClip(track);
        if (clip != null)
        {
            PlayClip(clip, track);
            ScrollToCurrent();
        }
        else
        {
            StopPlayback();
        }
    }

    private void ScrollToCurrent()
    {
        if (currentTrack == null || lastCols < 1)
            return;

        int idx = filteredTracks.IndexOf(currentTrack);
        if (idx < 0)
            return;

        int row = idx / lastCols;
        // Leave one row of context above; the scroll view clamps the max automatically.
        scrollPosition.y = Mathf.Max(0f, row * lastRowHeight - lastRowHeight);
        Repaint();
    }

    private void PausePlayback()
    {
        if (playbackSource != null)
        {
            playbackSource.Pause();
            isPaused = true;
        }
    }

    private void ResumePlayback()
    {
        if (playbackSource != null)
        {
            playbackSource.UnPause();
            isPaused = false;
        }
    }

    private void StopPlayback()
    {
        if (playbackSource != null)
        {
            DestroyImmediate(playbackSource.gameObject);
            playbackSource = null;
        }
        currentClip = null;
        currentTrack = null;
        isPlaying = false;
        isPaused = false;
    }

    private readonly GUIContent reusableContent = new GUIContent();

    private string TruncateToHeight(string text, GUIStyle style, float width, float maxHeight)
    {
        if (string.IsNullOrEmpty(text))
            return text;

        reusableContent.text = text;
        if (style.CalcHeight(reusableContent, width) <= maxHeight)
            return text;

        string truncated = text;
        while (truncated.Length > 1)
        {
            truncated = truncated.Substring(0, truncated.Length - 1);
            reusableContent.text = truncated.TrimEnd() + "\u2026";
            if (style.CalcHeight(reusableContent, width) <= maxHeight)
                break;
        }

        return truncated.TrimEnd() + "\u2026";
    }

    private string FormatTime(float seconds)
    {
        int mins = Mathf.FloorToInt(seconds / 60);
        int secs = Mathf.FloorToInt(seconds % 60);
        return string.Format("{0:D2}:{1:D2}", mins, secs);
    }

    private void DrawPlayerBar()
    {
        EditorGUILayout.BeginHorizontal(EditorStyles.helpBox, GUILayout.Height(26));

        bool hasTrack = isPlaying && currentClip != null;

        // --- Left: transport + volume ---
        bool hasTracks = filteredTracks.Count > 0;

        using (new EditorGUI.DisabledScope(!hasTracks))
        {
            if (GUILayout.Button(new GUIContent("\u25C0 Prev", "Previous track"), GUILayout.Width(60), GUILayout.Height(20)))
                PlayPrev();
        }

        using (new EditorGUI.DisabledScope(!hasTrack))
        {
            string playLabel = isPaused ? "Resume" : "Pause";
            if (GUILayout.Button(playLabel, GUILayout.Width(70), GUILayout.Height(20)))
            {
                if (isPaused)
                    ResumePlayback();
                else
                    PausePlayback();
            }

            if (GUILayout.Button("Stop", GUILayout.Width(50), GUILayout.Height(20)))
            {
                StopPlayback();
            }
        }

        using (new EditorGUI.DisabledScope(!hasTracks))
        {
            if (GUILayout.Button(new GUIContent("Next \u25B6", "Next track"), GUILayout.Width(60), GUILayout.Height(20)))
                PlayNext();
        }

        GUILayout.Space(8);

        EditorGUILayout.LabelField("Vol", GUILayout.Width(26));
        EditorGUI.BeginChangeCheck();
        playbackVolume = GUILayout.HorizontalSlider(playbackVolume, 0f, 1f, GUILayout.Width(90));
        if (EditorGUI.EndChangeCheck() && playbackSource != null)
            playbackSource.volume = playbackVolume;
        EditorGUILayout.LabelField(Mathf.RoundToInt(playbackVolume * 100) + "%", EditorStyles.miniLabel, GUILayout.Width(34));

        GUILayout.Space(8);

        // --- Middle: track name + locate + progress (or filler when idle) ---
        if (hasTrack)
        {
            if (cachedProgressLabelStyle == null)
            {
                cachedProgressLabelStyle = new GUIStyle(EditorStyles.miniLabel);
                cachedProgressLabelStyle.alignment = TextAnchor.MiddleCenter;
                cachedProgressLabelStyle.normal.textColor = Color.white;
            }

            string trackName = currentTrack != null ? currentTrack.fileName : currentClip.name;
            EditorGUILayout.LabelField(trackName, EditorStyles.boldLabel, GUILayout.Width(220), GUILayout.Height(20));

            using (new EditorGUI.DisabledScope(currentTrack == null))
            {
                if (GUILayout.Button(new GUIContent("Locate", "Scroll the list to the playing track"),
                        EditorStyles.miniButton, GUILayout.Width(54), GUILayout.Height(18)))
                {
                    ScrollToCurrent();
                }
            }

            Rect r = GUILayoutUtility.GetRect(80, 16, GUILayout.ExpandWidth(true));

            float elapsed = playbackSource != null ? playbackSource.time : 0f;
            float progress = Mathf.Clamp01(elapsed / currentClip.length);

            EditorGUI.DrawRect(r, new Color(0.2f, 0.2f, 0.2f));
            EditorGUI.DrawRect(new Rect(r.x, r.y, r.width * progress, r.height), new Color(0.2f, 0.7f, 0.3f));
            EditorGUI.LabelField(r, FormatTime(elapsed) + " / " + FormatTime(currentClip.length), cachedProgressLabelStyle);

            if (r.Contains(Event.current.mousePosition) && Event.current.type == EventType.MouseDown && Event.current.button == 0)
            {
                float clickProgress = Mathf.Clamp01((Event.current.mousePosition.x - r.x) / r.width);
                if (playbackSource != null)
                    playbackSource.time = clickProgress * currentClip.length;
                Event.current.Use();
            }
        }
        else
        {
            EditorGUILayout.LabelField("No track playing", EditorStyles.miniLabel);
            GUILayout.FlexibleSpace();
        }

        GUILayout.Space(8);

        // --- Right: loop / auto / shuffle ---
        using (new EditorGUI.DisabledScope(!hasTrack))
        {
            EditorGUI.BeginChangeCheck();
            loopPlayback = GUILayout.Toggle(loopPlayback, "Loop", EditorStyles.miniButton, GUILayout.Width(46), GUILayout.Height(20));
            if (EditorGUI.EndChangeCheck() && playbackSource != null)
                playbackSource.loop = loopPlayback;
        }

        autoPlayNext = GUILayout.Toggle(autoPlayNext, new GUIContent("Auto", "Auto-play the next track when the current one ends"), EditorStyles.miniButtonLeft, GUILayout.Width(46), GUILayout.Height(20));
        shuffle = GUILayout.Toggle(shuffle, new GUIContent("Shuffle", "Pick a random next track instead of the next in order"), EditorStyles.miniButtonRight, GUILayout.Width(60), GUILayout.Height(20));

        EditorGUILayout.EndHorizontal();
    }

    private void DrawStatusBar()
    {
        EditorGUILayout.BeginHorizontal(EditorStyles.helpBox, GUILayout.Height(20));

        if (!string.IsNullOrEmpty(selectedCategory))
            EditorGUILayout.LabelField("Category: " + selectedCategory, EditorStyles.miniLabel);

        if (!string.IsNullOrEmpty(selectedSetting))
            EditorGUILayout.LabelField("Setting: " + selectedSetting, EditorStyles.miniLabel);

        if (!string.IsNullOrEmpty(selectedMood))
            EditorGUILayout.LabelField("Mood: " + selectedMood, EditorStyles.miniLabel);

        if (!string.IsNullOrEmpty(searchQuery))
            EditorGUILayout.LabelField("Search: \"" + searchQuery + "\"", EditorStyles.miniLabel);

        if (string.IsNullOrEmpty(selectedCategory) && string.IsNullOrEmpty(selectedSetting) && string.IsNullOrEmpty(selectedMood) && string.IsNullOrEmpty(searchQuery) && !showOnlyFavorites)
        {
            EditorGUILayout.LabelField("No filters active - showing all tracks", EditorStyles.miniLabel);
        }

        if (showOnlyFavorites)
            EditorGUILayout.LabelField("Favorites: " + favorites.Count, EditorStyles.miniLabel);

        GUILayout.FlexibleSpace();

        if (GUILayout.Button("Clear All Filters", EditorStyles.miniButton, GUILayout.Width(120)))
        {
            selectedCategory = "";
            selectedSetting = "";
            selectedMood = "";
            searchQuery = "";
            showOnlyLoops = false;
            showOnlyNonLoops = false;
            showOnlyFavorites = false;
            ApplyFilters();
        }

        EditorGUILayout.EndHorizontal();
    }

    private void OnInspectorUpdate()
    {
        if (isPlaying)
        {
            // A paused source also reports isPlaying == false, so only act when the
            // clip actually reached its end (not paused).
            if (!isPaused && (playbackSource == null || !playbackSource.isPlaying))
            {
                if (autoPlayNext)
                    PlayNext();
                else
                    StopPlayback();
                Repaint();
            }
            else if (!isPaused)
            {
                float now = (float)EditorApplication.timeSinceStartup;
                if (now - lastRepaintTime > 0.1f)
                {
                    lastRepaintTime = now;
                    Repaint();
                }
            }
        }
    }
}

[System.Serializable]
public class MusicTrack
{
    public string assetPath;
    public string fileName;
    public string fileExtension;
    public string primaryCategory;
    public string subGenre;
    public List<string> categories = new List<string>();
    public List<string> settings = new List<string>();
    public List<string> moods = new List<string>();
    public string folderName;
    public string collectionName;
    public bool isLooped;
    public bool isShort;

    [System.NonSerialized] public AudioClip cachedClip;
    [System.NonSerialized] public bool clipLoaded;
    [System.NonSerialized] public string cachedDisplayName;
    [System.NonSerialized] public float cachedNameWidth = -1f;
    [System.NonSerialized] public string searchBlob;

    public void classifyFromPath(string folderPath, string name)
    {
        string[] parts = folderPath.Split('/');
        folderName = parts.Length > 0 ? parts[parts.Length - 1] : "";
        collectionName = parts.Length > 0 ? parts[0] : "";

        AssignCategories(parts, name);
    }

    private void AssignCategories(string[] parts, string name)
    {
        categories.Clear();
        settings.Clear();
        moods.Clear();
        primaryCategory = "Other";
        subGenre = "";

        // Exclude the top-level collection folder (parts[0]) from keyword matching, so
        // collection names (e.g. "Massive Game...", "Big Cinematic...") don't contaminate
        // classification. The pack and any sub-folders are what carry the real signal.
        string[] relevant = parts;
        if (parts.Length > 1)
        {
            relevant = new string[parts.Length - 1];
            System.Array.Copy(parts, 1, relevant, 0, parts.Length - 1);
        }

        string fullPath = string.Join(" / ", relevant);
        string fullPathLower = fullPath.ToLower() + " " + name.ToLower();

        // 1) Curated per-pack rules: precise category / setting / mood for every known
        //    pack in the library. First matching rule wins, so specific keys go first.
        bool ruleMatched = ApplyPackRule(fullPath.ToLower());

        // 2) Unknown pack (e.g. a future update): keyword heuristics as a fallback.
        if (!ruleMatched)
        {
            DeterminePrimaryCategory(fullPath, fullPathLower);
            DetermineExtraCategories(fullPathLower, name.ToLower());
            DetermineSettings(fullPathLower);
            DetermineMoods(fullPathLower);
        }

        DetermineSubGenre(fullPath, fullPathLower);

        // 3) Mood refinement from sub-folders below the pack (mood-variant folders such
        //    as "Quiet Themes" or "Major Versions") and from the track name itself.
        string subPathLower = "";
        if (relevant.Length > 1)
        {
            string[] sub = new string[relevant.Length - 1];
            System.Array.Copy(relevant, 1, sub, 0, relevant.Length - 1);
            subPathLower = string.Join(" / ", sub).ToLower();
        }
        AddRefinementMoods(subPathLower + " " + name.ToLower());

        if (categories.Count == 0)
            categories.Add(primaryCategory);
        else if (!categories.Contains(primaryCategory))
            categories.Insert(0, primaryCategory);

        categories = categories.Distinct().ToList();
        settings = settings.Distinct().ToList();
        moods = moods.Distinct().ToList();
    }

    // One curated rule per known pack. key = lowercase fragment of the pack folder name;
    // cats = ';'-separated categories (first entry becomes the primary category);
    // sets = ';'-separated settings; moodList = ';'-separated moods.
    private class PackRule
    {
        public readonly string key;
        public readonly string cats;
        public readonly string sets;
        public readonly string moodList;

        public PackRule(string key, string cats, string sets, string moodList)
        {
            this.key = key;
            this.cats = cats;
            this.sets = sets;
            this.moodList = moodList;
        }
    }

    private static readonly PackRule[] PackRules = new PackRule[]
    {
        // --- Big Cinematic Collection ---
        new PackRule("beautiful and emotional", "Cinematic", "", "Dramatic;Romantic"),
        new PackRule("cinematic inspirational", "Cinematic", "", "Uplifting;Triumphant"),
        new PackRule("lyric and cute piano", "Piano", "", "Calm;Romantic"),
        new PackRule("positive pop", "Pop", "", "Happy;Uplifting"),
        new PackRule("sentimental and romantic", "Cinematic;Pop", "", "Romantic;Nostalgic"),

        // --- Big Multi-Genre Music Collection ---
        new PackRule("action cinematic logos", "Logo", "", ""),
        new PackRule("action combat orchestral", "Battle;Orchestral", "", "Dramatic"),
        new PackRule("action game music mix", "Action", "", "Energetic"),
        new PackRule("danger in space", "Cinematic", "Space", "Tense;Dark"),
        new PackRule("dark medieval", "Cinematic", "Medieval", "Dark"),
        new PackRule("dramatic electronic music", "Electronic;Ambient", "", "Dramatic;Tense"),
        new PackRule("dramatic retro game", "Chiptune", "Retro", "Dramatic"),
        new PackRule("emotional strings", "Orchestral", "", "Dramatic;Sad"),
        new PackRule("epic cinematic percussion", "Percussion", "", "Epic"),
        new PackRule("heavy riffs", "Heavy Metal;Rock", "", "Aggressive"),
        new PackRule("modern action rock", "Rock;Action", "Modern", "Energetic"),
        new PackRule("positive and calm orchestral", "Orchestral", "", "Calm;Uplifting"),
        new PackRule("scary and mystical dark space", "Ambient", "Horror;Space", "Scary;Mysterious;Dark"),
        new PackRule("scary horror ambience", "Ambient", "Horror", "Scary;Dark"),
        new PackRule("voice of the forest", "Ambient", "Nature", "Peaceful;Mysterious"),

        // --- Big Retro Game Music Collection ---
        new PackRule("retro action", "Action", "Retro", "Energetic"),
        new PackRule("retro adventure", "Adventure", "Retro", "Playful"),
        new PackRule("retro battle", "Battle", "Retro", "Energetic"),
        new PackRule("retro casual", "Casual", "Retro", "Happy;Playful"),
        new PackRule("retro platformer", "Platformer", "Retro", "Playful"),
        new PackRule("retro rock", "Rock", "Retro", "Energetic"),
        new PackRule("retro victory", "Victory/Defeat", "Retro", "Triumphant"),

        // --- Massive Game Music Collection ---
        new PackRule("action & dramatic soundtrack", "Action", "", "Dramatic;Energetic"),
        new PackRule("action game loops", "Action", "", "Energetic"),
        new PackRule("beat'em up", "Battle;Action", "", "Aggressive"),
        new PackRule("casual game music pack (acoustic", "Casual;Acoustic", "", "Happy;Playful"),
        new PackRule("casual game music", "Casual", "", "Happy;Playful"),
        new PackRule("combat music", "Battle", "", "Tense"),
        new PackRule("dramatic background music", "Cinematic", "", "Dramatic;Tense"),
        new PackRule("dramatic symphonic", "Orchestral", "", "Dramatic"),
        new PackRule("electronic dramatic pulsing", "Electronic", "", "Energetic;Tense"),
        new PackRule("energetic driving rock", "Rock", "", "Energetic"),
        new PackRule("epic percussion", "Percussion", "", "Epic"),
        new PackRule("fire vs ice", "Cinematic", "Fantasy", "Dramatic;Peaceful"),
        new PackRule("happy acoustic guitar", "Acoustic", "", "Happy"),
        new PackRule("horror & thriller ambient", "Ambient", "Horror", "Scary;Tense"),
        new PackRule("lyric & peaceful space", "Ambient", "Space", "Calm;Peaceful;Dreamy"),
        new PackRule("lyric & relaxing background", "Ambient", "", "Calm;Peaceful"),
        new PackRule("lyric fantasy background", "Cinematic", "Fantasy", "Calm;Dreamy"),
        new PackRule("lyric voices", "Choir", "", "Solemn;Calm"),
        new PackRule("orchestral loops", "Orchestral", "", "Epic"),
        new PackRule("romantic pop", "Pop", "", "Romantic;Dreamy"),
        new PackRule("short action logos", "Logo", "", ""),
        new PackRule("short hard rock", "Heavy Metal", "", "Aggressive"),
        new PackRule("space ambience", "Ambient", "Space", "Calm;Mysterious"),
        new PackRule("space music pack - puzzle", "Puzzle;Casual", "Space", "Happy;Playful"),
        new PackRule("triumphant orchestral", "Orchestral", "", "Triumphant;Epic"),

        // --- Mega Game Collection ---
        new PackRule("abstract game music", "Electronic", "", ""),
        new PackRule("action & combat percussion", "Percussion;Battle", "", "Tense"),
        new PackRule("action percussion", "Percussion;Action", "", "Energetic"),
        new PackRule("action powerful energy", "Action", "", "Aggressive"),
        new PackRule("action soundtrack pack", "Action", "", "Energetic"),
        new PackRule("adventure orchestral", "Orchestral;Adventure", "", "Epic"),
        new PackRule("battle music pack", "Battle", "", "Tense"),
        new PackRule("casual arcade", "Casual", "", "Happy;Playful"),
        new PackRule("cosmos music", "Cinematic;Ambient", "Space", "Dreamy;Mysterious"),
        new PackRule("electronic abstract", "Electronic", "", ""),
        new PackRule("electronic industrial", "Industrial;Electronic", "", "Energetic"),
        new PackRule("energy hard rock", "Heavy Metal", "", "Aggressive"),
        new PackRule("epic battle trailers", "Trailer;Battle", "", "Epic"),
        new PackRule("epic rock", "Rock", "", "Epic"),
        new PackRule("epic trailer", "Trailer", "", "Epic"),
        new PackRule("epic track", "Cinematic", "", "Epic"),
        new PackRule("fantasy adventure", "Adventure", "Fantasy", ""),
        new PackRule("logos pack", "Logo", "", ""),
        new PackRule("medieval adventure", "Adventure", "Medieval", ""),
        new PackRule("medieval music", "Cinematic", "Medieval", ""),
        new PackRule("scary mystical", "Cinematic", "Horror;Fantasy", "Scary;Mysterious"),
        new PackRule("mystical music", "Cinematic", "Fantasy", "Mysterious"),
        new PackRule("real rock", "Rock", "", "Energetic"),
        // Must precede the generic "rock music pack" rule below (its name contains it).
        new PackRule("powerful & brutal rock", "Heavy Metal", "", "Aggressive"),
        new PackRule("rock music pack", "Rock", "", "Energetic"),
        new PackRule("short action trailer", "Trailer;Action", "", "Energetic"),
        new PackRule("space adventure", "Adventure", "Space", ""),

        // --- _DIFFERENT MUSIC (bonus remasters, mood sub-folders) ---
        new PackRule("emotional and romantic", "Pop", "", "Romantic"),
        new PackRule("emotional story", "Pop", "", "Nostalgic;Sad"),
        new PackRule("motivational uplifting", "Pop", "", "Uplifting;Happy"),
        new PackRule("positive and inspiring corporate", "Corporate;Pop", "", "Uplifting"),
        new PackRule("romantic and dreaming", "Pop", "", "Romantic;Dreamy"),
        new PackRule("sentimental story", "Pop", "", "Nostalgic"),
        new PackRule("simple and positive corporate", "Corporate;Pop", "", "Happy"),
        // Generic fallback for tracks sitting directly in the bonus-remasters root;
        // must stay AFTER the specific sub-folder rules above (their paths contain
        // "commercial pop" too, and the first matching rule wins).
        new PackRule("commercial pop", "Pop", "", "Uplifting"),

        // --- Updates 1.26 - 1.31 ---
        new PackRule("destructive force", "Action", "", "Aggressive;Tense"),
        new PackRule("feel the fear", "Cinematic", "Horror", "Scary;Tense"),
        new PackRule("funny cartoon", "Casual", "Cartoon", "Playful;Happy"),
        new PackRule("space journey", "Cinematic", "Space", "Dreamy;Calm"),
        new PackRule("space threat", "Cinematic;Action", "Space", "Tense;Dark"),
        new PackRule("dark modern ambient", "Ambient", "Modern", "Dark"),
        new PackRule("dramatic techno pulses", "Techno;Electronic", "", "Tense;Dramatic"),
        new PackRule("old school rock", "Rock", "", "Energetic"),
        new PackRule("simple and positive casual", "Casual", "", "Happy"),
        new PackRule("close your eyes and fly", "Ambient", "", "Dreamy;Peaceful"),
        new PackRule("tension themes", "Cinematic", "", "Tense;Dark"),
        new PackRule("welcome to the magical", "Cinematic", "Fantasy", "Mysterious"),
        new PackRule("cinematic synth", "Synth", "", ""),
        new PackRule("industrial techno", "Industrial;Techno", "", "Energetic"),
        new PackRule("electronica", "Electronic", "", ""),
        new PackRule("sound of 80s", "Synth", "80s", "Nostalgic"),
        new PackRule("trap music", "Trap", "Modern", "Energetic"),
        new PackRule("electronic action", "Electronic;Action", "", "Energetic"),
        new PackRule("epic cinematic soundtrack", "Cinematic", "", "Epic"),
        new PackRule("melancholic music", "Cinematic", "", "Melancholic;Sad"),
        new PackRule("8-bit soundtrack", "Chiptune", "Retro", ""),
        new PackRule("action cinematic music", "Action", "", "Energetic;Dramatic"),
        new PackRule("electronic high", "Electronic", "Cyber", ""),
    };

    private bool ApplyPackRule(string pathLower)
    {
        for (int i = 0; i < PackRules.Length; i++)
        {
            PackRule r = PackRules[i];
            if (!pathLower.Contains(r.key))
                continue;

            string[] cats = r.cats.Split(';');
            primaryCategory = cats[0];
            for (int j = 0; j < cats.Length; j++)
                categories.Add(cats[j]);

            if (r.sets.Length > 0)
            {
                string[] sets = r.sets.Split(';');
                for (int j = 0; j < sets.Length; j++)
                    settings.Add(sets[j]);
            }

            if (r.moodList.Length > 0)
            {
                string[] ms = r.moodList.Split(';');
                for (int j = 0; j < ms.Length; j++)
                    moods.Add(ms[j]);
            }

            return true;
        }
        return false;
    }

    // Additive mood hints from mood-variant sub-folders and the track name. Only safe,
    // specific words here: this runs for every track on top of the pack-level rule.
    private void AddRefinementMoods(string s)
    {
        if (s.Contains("quiet"))
            moods.Add("Calm");
        if (s.Contains("heavy themes"))
            moods.Add("Energetic");
        if (s.Contains("major versions"))
            moods.Add("Uplifting");
        if (s.Contains("minor versions"))
            moods.Add("Melancholic");
        if (s.Contains("calm"))
            moods.Add("Calm");
        if (s.Contains("sentimental"))
            moods.Add("Nostalgic");
        if (s.Contains("romantic"))
            moods.Add("Romantic");
        if (s.Contains("peaceful"))
            moods.Add("Peaceful");
        if (s.Contains("relax"))
            moods.Add("Peaceful");
        if (s.Contains("inspiring") || s.Contains("uplifting"))
            moods.Add("Uplifting");
        if (s.Contains("dream"))
            moods.Add("Dreamy");
        if (s.Contains("happy"))
            moods.Add("Happy");
        if (s.Contains("victory"))
            moods.Add("Triumphant");
        if (s.Contains("defeat"))
            moods.Add("Sad");
    }

    // Setting / world facet, independent from genre & mood. A track can match several.
    private void DetermineSettings(string s)
    {
        settings.Clear();

        if (s.Contains("fantasy") || s.Contains("magical") || s.Contains("magic") || s.Contains("mystical") ||
            s.Contains("enchant") || s.Contains("wizard") || s.Contains("dragon") || s.Contains("fire vs ice"))
            settings.Add("Fantasy");

        if (s.Contains("space") || s.Contains("cosmos") || s.Contains("cosmic") || s.Contains("galaxy") ||
            s.Contains("galactic") || s.Contains("interstellar") || s.Contains("starship") || s.Contains("nebula") ||
            s.Contains("orbit") || s.Contains("universe") || s.Contains("planet"))
            settings.Add("Space");

        if (s.Contains("cyber") || s.Contains("robot") || s.Contains("mech ") || s.Contains("futuristic") ||
            s.Contains("high-tech") || s.Contains("electronic high") || s.Contains("hightech") || s.Contains("hi-tech") ||
            s.Contains("digital") || s.Contains("glitch") || s.Contains("sci-fi") || s.Contains("scifi"))
            settings.Add("Cyber");

        if (s.Contains("medieval") || s.Contains("ancient") || s.Contains("knight") || s.Contains("castle") ||
            s.Contains("old school"))
            settings.Add("Medieval");

        if (s.Contains("horror") || s.Contains("scary") || s.Contains("creepy") || s.Contains("thriller") ||
            s.Contains("fear") || s.Contains("dread") || s.Contains("haunt") || s.Contains("dark space ambient"))
            settings.Add("Horror");

        if (s.Contains("retro") || s.Contains("8-bit") || s.Contains("8 bit") || s.Contains("16-bit") ||
            s.Contains("nes)") || s.Contains(" nes") || s.Contains("genesis") || s.Contains("chiptune") || s.Contains("pixel"))
            settings.Add("Retro");

        if (s.Contains("nature") || s.Contains("forest") || s.Contains("woodland") || s.Contains("jungle") ||
            s.Contains("ocean") || s.Contains("river"))
            settings.Add("Nature");

        if (s.Contains("cartoon") || s.Contains("funny") || s.Contains("casual") || s.Contains("arcade") ||
            s.Contains("cute") || s.Contains("playful") || s.Contains("comic"))
            settings.Add("Cartoon");

        if (s.Contains("80s") || s.Contains("synthwave") || s.Contains("retrowave") || s.Contains("outrun"))
            settings.Add("80s");

        if (s.Contains("modern") || s.Contains("urban") || s.Contains("corporate") || s.Contains(" city") ||
            s.Contains("business"))
            settings.Add("Modern");

        settings = settings.Distinct().ToList();
    }

    // Categories facet = genre / style + use-case (scenario). Mood & setting live in
    // their own facets. Order: specific use-case first, then genre (specific -> broad).
    private void DeterminePrimaryCategory(string fullPath, string fullPathLower)
    {
        string s = fullPathLower;

        // --- Use-case / scenario ---
        if (s.Contains("logo") || s.Contains("stinger"))
            primaryCategory = "Logo";
        else if (s.Contains("trailer"))
            primaryCategory = "Trailer";
        else if (s.Contains("victory") || s.Contains("defeat") || s.Contains("briefing") || s.Contains("game over"))
            primaryCategory = "Victory/Defeat";
        else if (s.Contains("battle") || s.Contains("combat") || s.Contains("beat'em up") || s.Contains("war "))
            primaryCategory = "Battle";
        else if (s.Contains("action"))
            primaryCategory = "Action";
        else if (s.Contains("platformer") || s.Contains("platform"))
            primaryCategory = "Platformer";
        else if (s.Contains("puzzle"))
            primaryCategory = "Puzzle";
        else if (s.Contains("casual") || s.Contains("arcade"))
            primaryCategory = "Casual";
        else if (s.Contains("adventure") || s.Contains("explor"))
            primaryCategory = "Adventure";
        // --- Genre / instrumentation ---
        else if (s.Contains("heavy riff") || s.Contains("hard rock") || s.Contains("metal") || s.Contains("powerful & brutal") || s.Contains("brutal"))
            primaryCategory = "Heavy Metal";
        else if (s.Contains("rock") || s.Contains("riff"))
            primaryCategory = "Rock";
        else if (s.Contains("piano"))
            primaryCategory = "Piano";
        else if (s.Contains("choir") || s.Contains("lyric voices") || s.Contains("choral"))
            primaryCategory = "Choir";
        else if (s.Contains("acoustic") || s.Contains("guitar"))
            primaryCategory = "Acoustic";
        else if (s.Contains("trap"))
            primaryCategory = "Trap";
        else if (s.Contains("techno"))
            primaryCategory = "Techno";
        else if (s.Contains("8-bit") || s.Contains("chiptune"))
            primaryCategory = "Chiptune";
        else if (s.Contains("synth") || s.Contains("electronica"))
            primaryCategory = "Synth";
        else if (s.Contains("industrial"))
            primaryCategory = "Industrial";
        else if (s.Contains("electronic") || s.Contains("abstract") || s.Contains("high-tech") || s.Contains("electronic high") || s.Contains("hightech") || s.Contains("digital"))
            primaryCategory = "Electronic";
        else if (s.Contains("percussion"))
            primaryCategory = "Percussion";
        else if (s.Contains("orchestral") || s.Contains("symphonic") || s.Contains("strings"))
            primaryCategory = "Orchestral";
        else if (s.Contains("ambient") || s.Contains("atmosphere") || s.Contains("soundscape"))
            primaryCategory = "Ambient";
        else if (s.Contains("corporate") || s.Contains("business"))
            primaryCategory = "Corporate";
        else if (s.Contains(" pop") || s.Contains("pop "))
            primaryCategory = "Pop";
        else if (s.Contains("cinematic") || s.Contains("soundtrack") || s.Contains("film score") ||
                 s.Contains("beautiful and emotional") || s.Contains("sentimental and romantic") || s.Contains("inspirational"))
            primaryCategory = "Cinematic";
        else
            // Fallback: the whole library is game/cinematic music, so anything without a
            // distinct genre is treated as Cinematic rather than a meaningless "Other".
            primaryCategory = "Cinematic";
    }

    private void DetermineSubGenre(string fullPath, string fullPathLower)
    {
        if (fullPathLower.Contains("beautiful and emotional"))
            subGenre = "Beautiful & Emotional";
        else if (fullPathLower.Contains("cinematic inspirational"))
            subGenre = "Inspirational";
        else if (fullPathLower.Contains("positive pop"))
            subGenre = "Positive Pop";
        else if (fullPathLower.Contains("sentimental and romantic"))
            subGenre = "Sentimental & Romantic";
        else if (fullPathLower.Contains("battle music"))
            subGenre = "Battle";
        else if (fullPathLower.Contains("combat music"))
            subGenre = "Combat";
        else if (fullPathLower.Contains("space adventure"))
            subGenre = "Space Adventure";
        else if (fullPathLower.Contains("epic rock"))
            subGenre = "Epic Rock";
        else if (fullPathLower.Contains("epic track") || fullPathLower.Contains("epic trailer"))
            subGenre = "Epic";
        else if (fullPathLower.Contains("electronic abstract"))
            subGenre = "Electronic Abstract";
        else if (fullPathLower.Contains("electronic industrial"))
            subGenre = "Industrial Electronic";
        else if (fullPathLower.Contains("energy hard rock"))
            subGenre = "Hard Rock";
        else if (fullPathLower.Contains("scary mystical"))
            subGenre = "Scary & Mystical";
        else if (fullPathLower.Contains("short action trailer"))
            subGenre = "Action Trailer";
        else if (fullPathLower.Contains("fantasy adventure"))
            subGenre = "Fantasy Adventure";
        else if (fullPathLower.Contains("medieval music"))
            subGenre = "Medieval";
        else if (fullPathLower.Contains("mystical music"))
            subGenre = "Mystical";
        else if (fullPathLower.Contains("real rock") || fullPathLower.Contains("rock music"))
            subGenre = "Rock";
        else if (fullPathLower.Contains("cosmos"))
            subGenre = "Cosmos";
        else if (fullPathLower.Contains("abstract game"))
            subGenre = "Abstract";
        else if (fullPathLower.Contains("action soundtrack"))
            subGenre = "Action Soundtrack";
        else if (fullPathLower.Contains("adventure orchestral"))
            subGenre = "Adventure Orchestral";
        else if (fullPathLower.Contains("casual arcade"))
            subGenre = "Casual Arcade";
        else if (fullPathLower.Contains("lyric voices"))
            subGenre = "Choir";
        else if (fullPathLower.Contains("medieval adventure"))
            subGenre = "Medieval Adventure";
        else if (fullPathLower.Contains("romantic pop") || fullPathLower.Contains("visual novel"))
            subGenre = "Romantic";
        else if (fullPathLower.Contains("lyric fantasy"))
            subGenre = "Fantasy";
        else if (fullPathLower.Contains("retro action"))
            subGenre = "Retro Action";
        else if (fullPathLower.Contains("retro adventure"))
            subGenre = "Retro Adventure";
        else if (fullPathLower.Contains("retro battle"))
            subGenre = "Retro Battle";
        else if (fullPathLower.Contains("retro casual"))
            subGenre = "Retro Casual";
        else if (fullPathLower.Contains("retro platformer"))
            subGenre = "Retro Platformer";
        else if (fullPathLower.Contains("retro rock"))
            subGenre = "Retro Rock";
        else if (fullPathLower.Contains("retro victory"))
            subGenre = "Victory/Defeat";
        else if (fullPathLower.Contains("8-bit soundtrack"))
            subGenre = "8-Bit";
        else if (fullPathLower.Contains("electronic high-tech"))
            subGenre = "High-Tech";
        else if (fullPathLower.Contains("cinematic synth"))
            subGenre = "Cinematic Synth";
        else if (fullPathLower.Contains("electronica"))
            subGenre = "Electronica";
        else if (fullPathLower.Contains("industrial techno"))
            subGenre = "Industrial Techno";
        else if (fullPathLower.Contains("sound of 80s"))
            subGenre = "80s";
        else if (fullPathLower.Contains("trap music"))
            subGenre = "Trap";
        else if (fullPathLower.Contains("electronic action music"))
            subGenre = "Electronic Action";
        else if (fullPathLower.Contains("epic cinematic soundtrack"))
            subGenre = "Epic Cinematic";
        else if (fullPathLower.Contains("melancholic music"))
            subGenre = "Melancholic";
        else if (fullPathLower.Contains("dark modern ambient"))
            subGenre = "Dark Ambient";
        else if (fullPathLower.Contains("dramatic techno pulses"))
            subGenre = "Techno Pulses";
        else if (fullPathLower.Contains("old school rock"))
            subGenre = "Old School Rock";
        else if (fullPathLower.Contains("simple and positive casual"))
            subGenre = "Casual Positive";
        else if (fullPathLower.Contains("close your eyes"))
            subGenre = "Relaxing";
        else if (fullPathLower.Contains("tension theme"))
            subGenre = "Tension";
        else if (fullPathLower.Contains("welcome to the magical"))
            subGenre = "Magical";
        else if (fullPathLower.Contains("funny cartoon"))
            subGenre = "Cartoon";
        else if (fullPathLower.Contains("powerful & brutal"))
            subGenre = "Brutal Rock";
        else if (fullPathLower.Contains("space journey"))
            subGenre = "Space Journey";
        else if (fullPathLower.Contains("space threat"))
            subGenre = "Space Threat";
        else if (fullPathLower.Contains("destructive force"))
            subGenre = "Destructive Force";
        else if (fullPathLower.Contains("feel the fear"))
            subGenre = "Fear";
        else if (fullPathLower.Contains("bonus remaster"))
            subGenre = "Bonus Remaster";
        else if (fullPathLower.Contains("standalone"))
            subGenre = "Standalone";
        else
            subGenre = primaryCategory;
    }

    // Extra Categories = additional genre / style + use-case tags (a track can match
    // several). Mood & setting are handled by DetermineMoods / DetermineSettings.
    private void DetermineExtraCategories(string fullPathLower, string nameLower)
    {
        string c = fullPathLower + " " + nameLower;

        // --- Genre / instrumentation ---
        if (c.Contains("heavy riff") || c.Contains("hard rock") || c.Contains("metal") || c.Contains("brutal"))
            categories.Add("Heavy Metal");
        if (c.Contains("rock") || c.Contains("riff"))
            categories.Add("Rock");
        if (c.Contains("piano"))
            categories.Add("Piano");
        if (c.Contains("acoustic") || c.Contains("guitar"))
            categories.Add("Acoustic");
        if (c.Contains("choir") || c.Contains("lyric voices") || c.Contains("choral"))
            categories.Add("Choir");
        if (c.Contains("orchestral") || c.Contains("symphonic") || c.Contains("string"))
            categories.Add("Orchestral");
        if (c.Contains("cinematic") || c.Contains("soundtrack") || c.Contains("film") || c.Contains("score") ||
            c.Contains("beautiful and emotional") || c.Contains("sentimental and romantic") || c.Contains("inspirational"))
            categories.Add("Cinematic");
        if (c.Contains("ambient") || c.Contains("atmosphere") || c.Contains("soundscape") || c.Contains("drone"))
            categories.Add("Ambient");
        if (c.Contains("trap"))
            categories.Add("Trap");
        if (c.Contains("techno"))
            categories.Add("Techno");
        if (c.Contains("synth") || c.Contains("electronica"))
            categories.Add("Synth");
        if (c.Contains("industrial") || c.Contains("mechanical") || c.Contains("work harder"))
            categories.Add("Industrial");
        if (c.Contains("electronic") || c.Contains("abstract") || c.Contains("high-tech") || c.Contains("hightech") || c.Contains("digital") || c.Contains("pulse"))
            categories.Add("Electronic");
        if (c.Contains("8-bit") || c.Contains("chiptune"))
            categories.Add("Chiptune");
        if (c.Contains("percussion"))
            categories.Add("Percussion");
        if (c.Contains("corporate") || c.Contains("business") || c.Contains("professional"))
            categories.Add("Corporate");
        if (c.Contains(" pop") || c.Contains("pop "))
            categories.Add("Pop");

        // --- Use-case / scenario ---
        if (c.Contains("battle") || c.Contains("combat") || c.Contains("beat'em up"))
            categories.Add("Battle");
        if (c.Contains("action") || c.Contains("fight"))
            categories.Add("Action");
        if (c.Contains("trailer"))
            categories.Add("Trailer");
        if (c.Contains("logo") || c.Contains("stinger"))
            categories.Add("Logo");
        if (c.Contains("victory") || c.Contains("defeat") || c.Contains("briefing"))
            categories.Add("Victory/Defeat");
        if (c.Contains("puzzle"))
            categories.Add("Puzzle");
        if (c.Contains("casual") || c.Contains("arcade"))
            categories.Add("Casual");
        if (c.Contains("adventure") || c.Contains("explor"))
            categories.Add("Adventure");
        if (c.Contains("platformer") || c.Contains("platform"))
            categories.Add("Platformer");
    }

    // Mood facet = emotional tone. A track can match several moods.
    private void DetermineMoods(string s)
    {
        moods.Clear();

        if (s.Contains("happy") || s.Contains("cheerful") || s.Contains("joyful") || s.Contains("upbeat") || s.Contains("sunny"))
            moods.Add("Happy");
        if (s.Contains("playful") || s.Contains("funny") || s.Contains("cartoon") || s.Contains("quirky") || s.Contains("comic") || s.Contains("cute") || s.Contains("silly"))
            moods.Add("Playful");
        if (s.Contains("calm") || s.Contains("soft") || s.Contains("gentle") || s.Contains("mellow"))
            moods.Add("Calm");
        if (s.Contains("peaceful") || s.Contains("relax") || s.Contains("serene") || s.Contains("tranquil"))
            moods.Add("Peaceful");
        if (s.Contains(" sad") || s.Contains("sorrow") || s.Contains("grief") || s.Contains("tearful") || s.Contains("crying"))
            moods.Add("Sad");
        if (s.Contains("melancholic") || s.Contains("melancholy") || s.Contains("wistful") || s.Contains("somber"))
            moods.Add("Melancholic");
        if (s.Contains("nostalg") || s.Contains("sentimental") || s.Contains("memory") || s.Contains("reminisc"))
            moods.Add("Nostalgic");
        if (s.Contains("romantic") || s.Contains("love") || s.Contains("tender") || s.Contains("warm romantic"))
            moods.Add("Romantic");
        if (s.Contains("dream") || s.Contains("ethereal") || s.Contains("floating") || s.Contains("lullaby") || s.Contains("close your eyes"))
            moods.Add("Dreamy");
        if (s.Contains("epic") || s.Contains("grandiose") || s.Contains("monumental") || s.Contains("heroic"))
            moods.Add("Epic");
        if (s.Contains("triumph") || s.Contains("victory") || s.Contains("glory") || s.Contains("heroic") || s.Contains("hero") || s.Contains("warrior") || s.Contains("fanfare"))
            moods.Add("Triumphant");
        if (s.Contains("uplifting") || s.Contains("inspiring") || s.Contains("inspiration") || s.Contains("motivational") || s.Contains("hopeful") || s.Contains("aspire") || s.Contains("positive"))
            moods.Add("Uplifting");
        if (s.Contains("energetic") || s.Contains("energy") || s.Contains("driving") || s.Contains("powerful") || s.Contains("power") || s.Contains("dynamic") || s.Contains("fast"))
            moods.Add("Energetic");
        if (s.Contains("tension") || s.Contains("tense") || s.Contains("suspense") || s.Contains("danger") || s.Contains("threat") || s.Contains("urgent") || s.Contains("pulsing"))
            moods.Add("Tense");
        if (s.Contains("dramatic") || s.Contains("emotional") || s.Contains("intense"))
            moods.Add("Dramatic");
        if (s.Contains("dark") || s.Contains("ominous") || s.Contains("shadow") || s.Contains("doom") || s.Contains("evil") || s.Contains("sinister") || s.Contains("grim"))
            moods.Add("Dark");
        if (s.Contains("scary") || s.Contains("horror") || s.Contains("creepy") || s.Contains("fear") || s.Contains("terror") || s.Contains("dread") || s.Contains("haunt") || s.Contains("thriller") || s.Contains("spooky"))
            moods.Add("Scary");
        if (s.Contains("aggressive") || s.Contains("brutal") || s.Contains("angry") || s.Contains("rage") || s.Contains("fierce") || s.Contains("savage"))
            moods.Add("Aggressive");
        if (s.Contains("mysterious") || s.Contains("mystical") || s.Contains("mystery") || s.Contains("magical") || s.Contains("enigmatic") || s.Contains("mystic"))
            moods.Add("Mysterious");
        if (s.Contains("solemn") || s.Contains("serious") || s.Contains("ceremonial") || s.Contains("sacred") || s.Contains("hymn"))
            moods.Add("Solemn");

        moods = moods.Distinct().ToList();
    }
}
