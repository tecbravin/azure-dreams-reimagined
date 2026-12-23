using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;

namespace AzureDreamsReimagined
{
    internal static class SaveFilePicker
    {
        internal const int MaxBytes = 1024 * 1024;
        private static Action<string> importing;
        private static Action<bool> exporting;

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private sealed class OpenFileName
        {
            public int size;
            public IntPtr owner, instance;
            public string filter, customFilter;
            public int maxCustomFilter, filterIndex;
            public IntPtr file;
            public int maxFile;
            public IntPtr fileTitle;
            public int maxFileTitle;
            public string initialDir, title;
            public int flags;
            public short fileOffset, fileExtension;
            public string defaultExtension;
            public IntPtr custData, hook;
            public string templateName;
            public IntPtr reserved;
            public int reserved2, flagsEx;
        }
        [DllImport("comdlg32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetOpenFileNameW([In, Out] OpenFileName data);
        [DllImport("comdlg32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetSaveFileNameW([In, Out] OpenFileName data);
        private static string WindowsPath(bool save)
        {
            var data = new OpenFileName {
                size = Marshal.SizeOf(typeof(OpenFileName)),
                filter = "Azure save (*.json)\0*.json\0All files (*.*)\0*.*\0\0",
                filterIndex = 1,
                maxFile = 32768,
                title = save ? "Export save" : "Import save",
                defaultExtension = "json",
                flags = 0x00080000 | 0x00000800 | 0x00000008 | (save ? 0x00000002 : 0x00001000)
            };
            var buffer = new char[data.maxFile];
            if (save) "AzureSave.json".CopyTo(0, buffer, 0, "AzureSave.json".Length);
            var pin = GCHandle.Alloc(buffer, GCHandleType.Pinned);
            try
            {
                data.file = pin.AddrOfPinnedObject();
                return (save ? GetSaveFileNameW(data) : GetOpenFileNameW(data)) ? Marshal.PtrToStringUni(data.file) : null;
            }
            finally { pin.Free(); }
        }
#endif

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern void SavePickerImport(string receiver);
        [DllImport("__Internal")] private static extern void SavePickerExport(string json, string receiver);
        [DllImport("__Internal")] private static extern void SavePickerCancel();
        private static GameObject receiver;
        private static void EnsureReceiver()
        {
            if (receiver != null) return;
            receiver = new GameObject("AzureSaveFilePicker");
            UnityEngine.Object.DontDestroyOnLoad(receiver);
            receiver.AddComponent<SaveFilePickerReceiver>();
        }
#endif
        internal static void Export(string json, Action<bool> done)
        {
            Cancel();
            if (string.IsNullOrEmpty(json) || Encoding.UTF8.GetByteCount(json) > MaxBytes) { done?.Invoke(false); return; }
#if UNITY_WEBGL && !UNITY_EDITOR
            EnsureReceiver();
            exporting = done;
            SavePickerExport(json, receiver.name);
#else
            try
            {
#if UNITY_EDITOR
                string path = UnityEditor.EditorUtility.SaveFilePanel("Export save", "", "AzureSave", "json");
#elif UNITY_STANDALONE_WIN
                string path = WindowsPath(true);
#else
                string path = Path.Combine(Application.persistentDataPath, "AzureSave.json");
#endif
                if (string.IsNullOrEmpty(path)) { done?.Invoke(false); return; }
#if !UNITY_EDITOR && !UNITY_STANDALONE_WIN
                // CreateNew prevents silent replacement on platforms without a file dialog.
                using (var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write))
                using (var writer = new StreamWriter(stream, new UTF8Encoding(false))) writer.Write(json);
#else
                File.WriteAllText(path, json, new UTF8Encoding(false));
#endif
                done?.Invoke(true);
            }
            catch (Exception) { done?.Invoke(false); }
#endif
        }
        internal static void Import(Action<string> done)
        {
            Cancel();
#if UNITY_WEBGL && !UNITY_EDITOR
            EnsureReceiver();
            importing = done;
            SavePickerImport(receiver.name);
#else
            try
            {
#if UNITY_EDITOR
                string path = UnityEditor.EditorUtility.OpenFilePanel("Import save", "", "json");
#elif UNITY_STANDALONE_WIN
                string path = WindowsPath(false);
#else
                string path = Path.Combine(Application.persistentDataPath, "AzureSave.json");
#endif
                if (string.IsNullOrEmpty(path)) { done?.Invoke(null); return; }
                if (new FileInfo(path).Length > MaxBytes) { done?.Invoke(string.Empty); return; }
                done?.Invoke(File.ReadAllText(path, Encoding.UTF8));
            }
            catch (Exception) { done?.Invoke(string.Empty); }
#endif
        }
        internal static void Cancel()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            SavePickerCancel();
#endif
            importing = null;
            exporting = null;
        }
        internal static void CompleteImport(string result)
        {
            var callback = importing;
            importing = null;
            callback?.Invoke(result);
        }
        internal static void CompleteExport(string result)
        {
            var callback = exporting;
            exporting = null;
            callback?.Invoke(result == "ok");
        }
    }
}
