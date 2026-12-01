using System.Runtime.InteropServices;
using NOBA.Archive.Core.Abstractions;
using NOBA.Archive.Core.Primitives;

namespace NOBA.Archive.Backends.SevenZip.Interop;

/// <summary>
/// <c>ICryptoGetTextPassword</c> as its own object with its own vtable, handed out by
/// <see cref="ComObjectBase.QueryOtherInterface"/>.
/// </summary>
/// <remarks>
/// The password crosses as a BSTR the handler frees. It never touches a command line, an environment
/// variable, or a temp file - which is what makes THREAT_MODEL.md T4 achievable with a native backend.
/// </remarks>
public sealed unsafe class PasswordProvider : ComObjectBase
{
    private readonly char[] _password;
    private readonly Action _onRequested;

    /// <summary>
    /// Takes the characters, not a string, and clears them on disposal.
    /// </summary>
    /// <remarks>
    /// <c>Password</c> refuses to hand out a <see cref="string"/> on purpose: a managed string cannot
    /// be wiped, may be interned, and is copied wherever the GC likes. The plaintext has to exist for
    /// the instant it takes to build the BSTR that <c>ICryptoGetTextPassword</c> demands, and this is
    /// the smallest window that can be arranged.
    /// </remarks>
    public PasswordProvider(char[] password, Action onRequested)
    {
        _password = password;
        _onRequested = onRequested;
    }

    protected override void DisposeCore() => Array.Clear(_password);

    protected override int MethodCount => 4;

    protected override bool Supports(in Guid iid) => iid == Iid.ICryptoGetTextPassword;

    protected override void FillVtable(nint* vtable) =>
        vtable[3] = (nint)(delegate* unmanaged<void*, nint*, int>)&CryptoGetTextPasswordThunk;

    [UnmanagedCallersOnly]
    private static int CryptoGetTextPasswordThunk(void* self, nint* password)
    {
        try
        {
            var instance = Resolve<PasswordProvider>(self);
            instance._onRequested();
            if (password is null)
            {
                return Hresult.E_INVALIDARG;
            }

            *password = BStr.Allocate(instance._password);
            return Hresult.S_OK;
        }
        catch
        {
            return Hresult.E_FAIL;
        }
    }
}

/// <summary>
/// <c>IArchiveRequestMemoryUseCallback</c>.
/// </summary>
/// <remarks>
/// 7-Zip requests permission before using decoder memory. The budget is checked against that native
/// request, before the decoder allocates it; metadata estimates are neither needed nor trusted.
/// </remarks>
internal sealed unsafe class MemoryUseCallback : ComObjectBase
{
    private const uint Allow = 1 << 0;
    private const uint Stop = 1 << 1;
    private const uint LimitExceeded = 1 << 10;

    private readonly IResourceGuard _guard;
    private GuardVerdict? _trip;

    public MemoryUseCallback(IResourceGuard guard) => _guard = guard;

    public GuardVerdict? Trip => Volatile.Read(ref _trip);

    protected override int MethodCount => 4;

    protected override bool Supports(in Guid iid) => iid == Iid.IArchiveRequestMemoryUseCallback;

    protected override void FillVtable(nint* vtable) =>
        vtable[3] = (nint)(delegate* unmanaged<void*, uint, uint, uint, void*, ulong, ulong*, uint*, int>)&RequestMemoryUseThunk;

    [UnmanagedCallersOnly]
    private static int RequestMemoryUseThunk(
        void* self,
        uint flags,
        uint indexType,
        uint index,
        void* path,
        ulong requiredSize,
        ulong* allowedSize,
        uint* answerFlags)
    {
        _ = flags;
        _ = indexType;
        _ = index;
        _ = path;

        try
        {
            if (allowedSize is null || answerFlags is null)
            {
                return Hresult.E_INVALIDARG;
            }

            var instance = Resolve<MemoryUseCallback>(self);
            var requested = requiredSize > long.MaxValue ? long.MaxValue : (long)requiredSize;
            var verdict = instance._guard.CheckMemoryBudget(ByteSize.FromBytes(requested));
            if (!verdict.IsTripped)
            {
                *answerFlags = Allow;
                return Hresult.S_OK;
            }

            Interlocked.CompareExchange(ref instance._trip, verdict, null);
            *answerFlags = Stop | LimitExceeded;
            return Hresult.S_OK;
        }
        catch
        {
            return Hresult.E_FAIL;
        }
    }
}

/// <summary>
/// <c>IArchiveOpenCallback</c>.
/// </summary>
/// <remarks>
/// <b>Finding.</b> A 7z archive written with encrypted headers (<c>-mhe=on</c>) cannot even be
/// <em>opened</em> without a password: <c>Open</c> returns <c>S_FALSE</c> when no open callback can
/// supply one. So the password prompt is not an extraction-time concern - <c>IArchiveSession</c> must be
/// able to request a password during <c>OpenAsync</c>, and <c>PasswordRequired</c> has to be a legal
/// outcome of opening, not only of extracting.
/// </remarks>
public sealed unsafe class OpenCallback : ComObjectBase
{
    private readonly char[]? _password;
    private readonly MemoryUseCallback _memoryUse;
    private PasswordProvider? _provider;

    public OpenCallback(char[]? password, IResourceGuard resourceGuard)
    {
        ArgumentNullException.ThrowIfNull(resourceGuard);
        _password = password;
        _memoryUse = new MemoryUseCallback(resourceGuard);
    }

    public int PasswordRequests { get; private set; }

    public GuardVerdict? MemoryBudgetTrip => _memoryUse.Trip;

    protected override int MethodCount => 5;

    protected override bool Supports(in Guid iid) => iid == Iid.IArchiveOpenCallback;

    protected override nint QueryOtherInterface(in Guid iid)
    {
        if (iid == Iid.IArchiveRequestMemoryUseCallback)
        {
            return _memoryUse.Pointer;
        }

        if (iid != Iid.ICryptoGetTextPassword || _password is null)
        {
            return 0;
        }

        _provider ??= new PasswordProvider(_password, () => PasswordRequests++);
        return _provider.Pointer;
    }

    protected override void FillVtable(nint* vtable)
    {
        vtable[3] = (nint)(delegate* unmanaged<void*, ulong*, ulong*, int>)&SetTotalThunk;
        vtable[4] = (nint)(delegate* unmanaged<void*, ulong*, ulong*, int>)&SetCompletedThunk;
    }

    protected override void DisposeCore()
    {
        _provider?.Dispose();
        _memoryUse.Dispose();
    }

    [UnmanagedCallersOnly]
    private static int SetTotalThunk(void* self, ulong* files, ulong* bytes) => Hresult.S_OK;

    [UnmanagedCallersOnly]
    private static int SetCompletedThunk(void* self, ulong* files, ulong* bytes) => Hresult.S_OK;
}
