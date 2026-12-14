#if UNITY_STANDALONE_WIN

using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace SFB {
    public class StandaloneFileBrowserWindows : IStandaloneFileBrowser {
        private const int MaxFileBufferChars = 65536;
        private const int MaxFolderPathChars = 4096;

        private const int OFN_ALLOWMULTISELECT = 0x00000200;
        private const int OFN_PATHMUSTEXIST = 0x00000800;
        private const int OFN_FILEMUSTEXIST = 0x00001000;
        private const int OFN_NOCHANGEDIR = 0x00000008;
        private const int OFN_OVERWRITEPROMPT = 0x00000002;
        private const int OFN_EXPLORER = 0x00080000;

        private const uint BIF_RETURNONLYFSDIRS = 0x00000001;
        private const uint BIF_NEWDIALOGSTYLE = 0x00000040;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct OpenFileName {
            public int lStructSize;
            public IntPtr hwndOwner;
            public IntPtr hInstance;
            public IntPtr lpstrFilter;
            public IntPtr lpstrCustomFilter;
            public int nMaxCustFilter;
            public int nFilterIndex;
            public IntPtr lpstrFile;
            public int nMaxFile;
            public IntPtr lpstrFileTitle;
            public int nMaxFileTitle;
            public IntPtr lpstrInitialDir;
            public IntPtr lpstrTitle;
            public int Flags;
            public short nFileOffset;
            public short nFileExtension;
            public IntPtr lpstrDefExt;
            public IntPtr lCustData;
            public IntPtr lpfnHook;
            public IntPtr lpTemplateName;
            public IntPtr pvReserved;
            public int dwReserved;
            public int FlagsEx;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct BrowseInfo {
            public IntPtr hwndOwner;
            public IntPtr pidlRoot;
            public IntPtr pszDisplayName;
            public IntPtr lpszTitle;
            public uint ulFlags;
            public IntPtr lpfn;
            public IntPtr lParam;
            public int iImage;
        }

        [DllImport("user32.dll")]
        private static extern IntPtr GetActiveWindow();

        [DllImport("comdlg32.dll", EntryPoint = "GetOpenFileNameW", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool GetOpenFileNameW(ref OpenFileName ofn);

        [DllImport("comdlg32.dll", EntryPoint = "GetSaveFileNameW", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool GetSaveFileNameW(ref OpenFileName ofn);

        [DllImport("shell32.dll", EntryPoint = "SHBrowseForFolderW", CharSet = CharSet.Unicode)]
        private static extern IntPtr SHBrowseForFolderW(ref BrowseInfo bi);

        [DllImport("shell32.dll", EntryPoint = "SHGetPathFromIDListW", CharSet = CharSet.Unicode)]
        private static extern bool SHGetPathFromIDListW(IntPtr pidl, IntPtr pszPath);

        [DllImport("ole32.dll")]
        private static extern void CoTaskMemFree(IntPtr pv);

        public string[] OpenFilePanel(string title, string directory, ExtensionFilter[] extensions, bool multiselect) {
            IntPtr fileBuffer = IntPtr.Zero;
            IntPtr filterPtr = IntPtr.Zero;
            IntPtr initialDirPtr = IntPtr.Zero;
            IntPtr titlePtr = IntPtr.Zero;

            try {
                fileBuffer = AllocZeroedUnicodeBuffer(MaxFileBufferChars);

                string filter = BuildWin32Filter(extensions);
                if (!string.IsNullOrEmpty(filter)) {
                    filterPtr = AllocUnicodeStringWithEmbeddedNulls(filter);
                }

                string initialDir = GetDirectoryPath(directory);
                if (!string.IsNullOrEmpty(initialDir)) {
                    initialDirPtr = Marshal.StringToHGlobalUni(initialDir);
                }

                if (!string.IsNullOrEmpty(title)) {
                    titlePtr = Marshal.StringToHGlobalUni(title);
                }

                var ofn = new OpenFileName {
                    lStructSize = Marshal.SizeOf(typeof(OpenFileName)),
                    hwndOwner = GetActiveWindow(),
                    lpstrFilter = filterPtr,
                    nFilterIndex = 1,
                    lpstrFile = fileBuffer,
                    nMaxFile = MaxFileBufferChars,
                    lpstrInitialDir = initialDirPtr,
                    lpstrTitle = titlePtr,
                    Flags = OFN_EXPLORER | OFN_FILEMUSTEXIST | OFN_PATHMUSTEXIST | OFN_NOCHANGEDIR
                            | (multiselect ? OFN_ALLOWMULTISELECT : 0)
                };

                if (!GetOpenFileNameW(ref ofn)) {
                    return Array.Empty<string>();
                }

                if (multiselect) {
                    return ParseMultiSelectBuffer(fileBuffer, MaxFileBufferChars);
                }

                string selected = Marshal.PtrToStringUni(fileBuffer);
                return string.IsNullOrEmpty(selected) ? Array.Empty<string>() : new[] { selected };
            }
            finally {
                FreeHGlobalIfSet(fileBuffer);
                FreeHGlobalIfSet(filterPtr);
                FreeHGlobalIfSet(initialDirPtr);
                FreeHGlobalIfSet(titlePtr);
            }
        }

        public void OpenFilePanelAsync(string title, string directory, ExtensionFilter[] extensions, bool multiselect, Action<string[]> cb) {
            cb?.Invoke(OpenFilePanel(title, directory, extensions, multiselect));
        }

        public string[] OpenFolderPanel(string title, string directory, bool multiselect) {
            IntPtr displayNamePtr = IntPtr.Zero;
            IntPtr titlePtr = IntPtr.Zero;
            IntPtr pathPtr = IntPtr.Zero;
            IntPtr pidl = IntPtr.Zero;

            try {
                displayNamePtr = AllocZeroedUnicodeBuffer(MaxFolderPathChars);
                pathPtr = AllocZeroedUnicodeBuffer(MaxFolderPathChars);

                if (!string.IsNullOrEmpty(title)) {
                    titlePtr = Marshal.StringToHGlobalUni(title);
                }

                var bi = new BrowseInfo {
                    hwndOwner = GetActiveWindow(),
                    pszDisplayName = displayNamePtr,
                    lpszTitle = titlePtr,
                    ulFlags = BIF_RETURNONLYFSDIRS | BIF_NEWDIALOGSTYLE
                };

                pidl = SHBrowseForFolderW(ref bi);
                if (pidl == IntPtr.Zero) {
                    return Array.Empty<string>();
                }

                if (!SHGetPathFromIDListW(pidl, pathPtr)) {
                    return Array.Empty<string>();
                }

                string selectedPath = Marshal.PtrToStringUni(pathPtr);
                return string.IsNullOrEmpty(selectedPath) ? Array.Empty<string>() : new[] { selectedPath };
            }
            finally {
                if (pidl != IntPtr.Zero) {
                    CoTaskMemFree(pidl);
                }
                FreeHGlobalIfSet(displayNamePtr);
                FreeHGlobalIfSet(titlePtr);
                FreeHGlobalIfSet(pathPtr);
            }
        }

        public void OpenFolderPanelAsync(string title, string directory, bool multiselect, Action<string[]> cb) {
            cb?.Invoke(OpenFolderPanel(title, directory, multiselect));
        }

        public string SaveFilePanel(string title, string directory, string defaultName, ExtensionFilter[] extensions) {
            IntPtr fileBuffer = IntPtr.Zero;
            IntPtr filterPtr = IntPtr.Zero;
            IntPtr initialDirPtr = IntPtr.Zero;
            IntPtr titlePtr = IntPtr.Zero;
            IntPtr defExtPtr = IntPtr.Zero;

            try {
                fileBuffer = AllocZeroedUnicodeBuffer(MaxFileBufferChars);

                if (!string.IsNullOrEmpty(defaultName)) {
                    char[] nameChars = defaultName.ToCharArray();
                    int copyCount = Math.Min(nameChars.Length, MaxFileBufferChars - 1);
                    Marshal.Copy(nameChars, 0, fileBuffer, copyCount);
                }

                string filter = BuildWin32Filter(extensions);
                if (!string.IsNullOrEmpty(filter)) {
                    filterPtr = AllocUnicodeStringWithEmbeddedNulls(filter);
                }

                string defaultExt = GetDefaultExtension(extensions);
                if (!string.IsNullOrEmpty(defaultExt)) {
                    defExtPtr = Marshal.StringToHGlobalUni(defaultExt);
                }

                string initialDir = GetDirectoryPath(directory);
                if (!string.IsNullOrEmpty(initialDir)) {
                    initialDirPtr = Marshal.StringToHGlobalUni(initialDir);
                }

                if (!string.IsNullOrEmpty(title)) {
                    titlePtr = Marshal.StringToHGlobalUni(title);
                }

                var ofn = new OpenFileName {
                    lStructSize = Marshal.SizeOf(typeof(OpenFileName)),
                    hwndOwner = GetActiveWindow(),
                    lpstrFilter = filterPtr,
                    nFilterIndex = 1,
                    lpstrFile = fileBuffer,
                    nMaxFile = MaxFileBufferChars,
                    lpstrInitialDir = initialDirPtr,
                    lpstrTitle = titlePtr,
                    lpstrDefExt = defExtPtr,
                    Flags = OFN_EXPLORER | OFN_PATHMUSTEXIST | OFN_OVERWRITEPROMPT | OFN_NOCHANGEDIR
                };

                if (!GetSaveFileNameW(ref ofn)) {
                    return string.Empty;
                }

                return Marshal.PtrToStringUni(fileBuffer) ?? string.Empty;
            }
            finally {
                FreeHGlobalIfSet(fileBuffer);
                FreeHGlobalIfSet(filterPtr);
                FreeHGlobalIfSet(initialDirPtr);
                FreeHGlobalIfSet(titlePtr);
                FreeHGlobalIfSet(defExtPtr);
            }
        }

        public void SaveFilePanelAsync(string title, string directory, string defaultName, ExtensionFilter[] extensions, Action<string> cb) {
            cb?.Invoke(SaveFilePanel(title, directory, defaultName, extensions));
        }

        private static IntPtr AllocZeroedUnicodeBuffer(int charCapacity) {
            int byteCount = charCapacity * sizeof(char);
            IntPtr ptr = Marshal.AllocHGlobal(byteCount);
            byte[] zeros = new byte[byteCount];
            Marshal.Copy(zeros, 0, ptr, byteCount);
            return ptr;
        }

        private static IntPtr AllocUnicodeStringWithEmbeddedNulls(string text) {
            char[] chars = text.ToCharArray();
            IntPtr ptr = Marshal.AllocHGlobal((chars.Length + 1) * sizeof(char));
            Marshal.Copy(chars, 0, ptr, chars.Length);
            Marshal.WriteInt16(ptr, chars.Length * sizeof(char), 0);
            return ptr;
        }

        private static void FreeHGlobalIfSet(IntPtr ptr) {
            if (ptr != IntPtr.Zero) {
                Marshal.FreeHGlobal(ptr);
            }
        }

        private static string[] ParseMultiSelectBuffer(IntPtr buffer, int maxChars) {
            var segments = new List<string>();
            int offsetChars = 0;

            while (offsetChars < maxChars) {
                IntPtr currentPtr = IntPtr.Add(buffer, offsetChars * sizeof(char));
                string segment = Marshal.PtrToStringUni(currentPtr);
                if (string.IsNullOrEmpty(segment)) {
                    break;
                }
                segments.Add(segment);
                offsetChars += segment.Length + 1;
            }

            if (segments.Count == 0) {
                return Array.Empty<string>();
            }
            if (segments.Count == 1) {
                return new[] { segments[0] };
            }

            string directory = segments[0];
            var results = new string[segments.Count - 1];
            for (int i = 1; i < segments.Count; i++) {
                results[i - 1] = Path.Combine(directory, segments[i]);
            }
            return results;
        }

        private static string NormalizeExtension(string ext) {
            if (string.IsNullOrWhiteSpace(ext)) {
                return string.Empty;
            }
            string trimmed = ext.Trim();
            while (trimmed.StartsWith("*.", StringComparison.Ordinal)) {
                trimmed = trimmed.Substring(2);
            }
            trimmed = trimmed.TrimStart('.');
            return trimmed;
        }

        private static string GetDefaultExtension(ExtensionFilter[] extensions) {
            if (extensions == null || extensions.Length == 0 || extensions[0].Extensions == null) {
                return string.Empty;
            }
            foreach (string rawExt in extensions[0].Extensions) {
                string normalized = NormalizeExtension(rawExt);
                if (!string.IsNullOrEmpty(normalized) && normalized != "*") {
                    return normalized;
                }
            }
            return string.Empty;
        }

        private static string BuildWin32Filter(ExtensionFilter[] extensions) {
            if (extensions == null || extensions.Length == 0) {
                return string.Empty;
            }

            var sb = new StringBuilder();
            bool hasAny = false;

            foreach (ExtensionFilter filter in extensions) {
                if (filter.Extensions == null || filter.Extensions.Length == 0) {
                    continue;
                }

                var patterns = new List<string>();
                foreach (string rawExt in filter.Extensions) {
                    string normalized = NormalizeExtension(rawExt);
                    if (string.IsNullOrEmpty(normalized)) {
                        continue;
                    }
                    patterns.Add(normalized == "*" ? "*.*" : "*." + normalized);
                }

                if (patterns.Count == 0) {
                    continue;
                }

                string patternJoined = string.Join(";", patterns);
                string label = string.IsNullOrEmpty(filter.Name)
                    ? patternJoined
                    : $"{filter.Name} ({patternJoined})";

                sb.Append(label).Append('\0').Append(patternJoined).Append('\0');
                hasAny = true;
            }

            if (!hasAny) {
                return string.Empty;
            }

            sb.Append('\0');
            return sb.ToString();
        }

        private static string GetDirectoryPath(string directory) {
            if (string.IsNullOrEmpty(directory)) {
                return string.Empty;
            }

            try {
                string directoryPath = Path.GetFullPath(directory);
                if (!directoryPath.EndsWith("\\", StringComparison.Ordinal)) {
                    directoryPath += "\\";
                }
                if (Path.GetPathRoot(directoryPath) == directoryPath) {
                    return directoryPath;
                }
                return Path.GetDirectoryName(directoryPath) + Path.DirectorySeparatorChar;
            }
            catch {
                return string.Empty;
            }
        }
    }
}

#endif
