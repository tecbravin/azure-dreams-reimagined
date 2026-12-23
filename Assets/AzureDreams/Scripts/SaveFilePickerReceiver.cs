using UnityEngine;
namespace AzureDreamsReimagined
{
    [UnityEngine.Scripting.Preserve]
    public sealed class SaveFilePickerReceiver : MonoBehaviour
    {
        [UnityEngine.Scripting.Preserve]
        public void ExportCompleted(string value) { SaveFilePicker.CompleteExport(value); }
        [UnityEngine.Scripting.Preserve]
        public void ImportCompleted(string value) { SaveFilePicker.CompleteImport(value == "__cancel__" ? null : value); }
    }
}


