using System.IO;
using System.Runtime.InteropServices;

namespace Learning;

// The shell can offer permanent deletion for oversized or non-local items.
// Require a recycle operation and veto any permanent delete in PreDeleteItem.
internal static class RecycleBin
{
    private const uint RecycleOnDelete = 0x00080000;
    private const uint Silent = 0x0004, NoConfirmation = 0x0010, NoErrorUI = 0x0400;
    private const uint DeleteRecycleIfPossible = 0x80;

    public static void Send(string path)
    {
        if (new DriveInfo(Path.GetPathRoot(path)!).DriveType != DriveType.Fixed)
            throw new IOException("로컬 고정 드라이브에서만 휴지통으로 보낼 수 있습니다.");

        var clsid = new Guid("3AD05575-8857-4850-9277-11B85BDB8E09");
        var operation = (IFileOperation)Activator.CreateInstance(Type.GetTypeFromCLSID(clsid, true)!)!;
        nint item = 0;
        try
        {
            var iid = new Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe");
            SHCreateItemFromParsingName(path, 0, ref iid, out item);
            var sink = new RecycleOnly();
            operation.SetOperationFlags(RecycleOnDelete | Silent | NoConfirmation | NoErrorUI);
            operation.DeleteItem(item, sink);
            operation.PerformOperations();
            operation.GetAnyOperationsAborted(out bool aborted);
            if (aborted || !sink.Recycled || Path.Exists(path))
                throw new IOException("휴지통으로 이동하지 못했습니다. 사용 중인 파일과 휴지통 설정을 확인하세요.");
        }
        catch (COMException ex)
        {
            throw new IOException($"휴지통으로 이동하지 못했습니다. {ex.Message}", ex);
        }
        finally
        {
            if (item != 0) Marshal.Release(item);
            Marshal.FinalReleaseComObject(operation);
        }
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, PreserveSig = false)]
    private static extern void SHCreateItemFromParsingName(string path, nint context, ref Guid iid, out nint item);

    // Unused IFileOperation slots are listed in native vtable order.
    [ComImport, Guid("947AAB5F-0A5C-4C13-B4D6-4BF7836FC9F8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IFileOperation
    {
        void Advise();
        void Unadvise();
        void SetOperationFlags(uint flags);
        void SetProgressMessage();
        void SetProgressDialog();
        void SetProperties();
        void SetOwnerWindow();
        void ApplyPropertiesToItem();
        void ApplyPropertiesToItems();
        void RenameItem();
        void RenameItems();
        void MoveItem();
        void MoveItems();
        void CopyItem();
        void CopyItems();
        void DeleteItem(nint item, IProgressSink sink);
        void DeleteItems();
        void NewItem();
        void PerformOperations();
        void GetAnyOperationsAborted([MarshalAs(UnmanagedType.Bool)] out bool aborted);
    }

    [ComVisible(true), Guid("04B0F1A7-9490-44BC-96E1-4296A31252E2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IProgressSink
    {
        void StartOperations();
        void FinishOperations(int result);
        void PreRenameItem(uint flags, nint item, nint name);
        void PostRenameItem(uint flags, nint item, nint name, int result, nint created);
        void PreMoveItem(uint flags, nint item, nint destination, nint name);
        void PostMoveItem(uint flags, nint item, nint destination, nint name, int result, nint created);
        void PreCopyItem(uint flags, nint item, nint destination, nint name);
        void PostCopyItem(uint flags, nint item, nint destination, nint name, int result, nint created);
        [PreserveSig] int PreDeleteItem(uint flags, nint item);
        void PostDeleteItem(uint flags, nint item, int result, nint created);
        void PreNewItem(uint flags, nint destination, nint name);
        void PostNewItem(uint flags, nint destination, nint name, nint template, uint attributes, int result, nint created);
        void UpdateProgress(uint total, uint done);
        void ResetTimer();
        void PauseTimer();
        void ResumeTimer();
    }

    [ComVisible(true), ClassInterface(ClassInterfaceType.None)]
    private sealed class RecycleOnly : IProgressSink
    {
        public bool Recycled { get; private set; }
        public int PreDeleteItem(uint flags, nint item) =>
            (flags & DeleteRecycleIfPossible) != 0 ? 0 : unchecked((int)0x80004004);
        public void PostDeleteItem(uint flags, nint item, int result, nint created) =>
            Recycled = result >= 0 && (flags & DeleteRecycleIfPossible) != 0;
        public void StartOperations() { }
        public void FinishOperations(int result) { }
        public void PreRenameItem(uint flags, nint item, nint name) { }
        public void PostRenameItem(uint flags, nint item, nint name, int result, nint created) { }
        public void PreMoveItem(uint flags, nint item, nint destination, nint name) { }
        public void PostMoveItem(uint flags, nint item, nint destination, nint name, int result, nint created) { }
        public void PreCopyItem(uint flags, nint item, nint destination, nint name) { }
        public void PostCopyItem(uint flags, nint item, nint destination, nint name, int result, nint created) { }
        public void PreNewItem(uint flags, nint destination, nint name) { }
        public void PostNewItem(uint flags, nint destination, nint name, nint template, uint attributes, int result, nint created) { }
        public void UpdateProgress(uint total, uint done) { }
        public void ResetTimer() { }
        public void PauseTimer() { }
        public void ResumeTimer() { }
    }
}
