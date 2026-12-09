using Dictum.Mac.Interop;

namespace Dictum.Mac.Shell;

/// <summary>
/// The SecItem calls <see cref="KeychainStore"/> makes, one per member, each returning the OSStatus as the call did. The store
/// decides what every status means; this seam only builds the CF query, makes the call and copies the result out, so each of
/// those decisions is tested with a fake on every OS (MacKeychainStoreTests) and the native side by the gated real-keychain tests.
/// Every per-entry query is class generic password, service, account, not synchronisable.
/// </summary>
internal interface IKeychainItems
{
    /// <summary>SecItemAdd of a new entry with <paramref name="label"/> and <paramref name="value"/> as its data.</summary>
    int Add(string service, string account, string label, byte[] value);

    /// <summary>SecItemUpdate of the matching entry's data to <paramref name="value"/>.</summary>
    int Update(string service, string account, byte[] value);

    /// <summary>SecItemCopyMatching with kSecReturnData, match one. <paramref name="value"/>: a copy of the data on success, null
    /// when the call returned something other than data (the caller clears the array).</summary>
    int Read(string service, string account, out byte[]? value);

    /// <summary>SecItemDelete of the matching entry.</summary>
    int Delete(string service, string account);

    /// <summary>SecItemCopyMatching with kSecReturnAttributes, match all, for one service (no data is decrypted).
    /// <paramref name="accounts"/>: each entry's account on success (entries that are not a dictionary with a string account
    /// are skipped), null when the call returned something other than a list.</summary>
    int Accounts(string service, out IReadOnlyList<string>? accounts);

    /// <summary>SecItemCopyMatching with kSecReturnAttributes, match one: the availability lookup.</summary>
    int Find(string service, string account);

    /// <summary>The status's name and number with the system's message (<see cref="Sec.Describe"/>).</summary>
    string Describe(int status);
}

/// <summary>The SecItem calls against the login keychain (Security.framework). The only part of the store that is native.</summary>
internal sealed class NativeKeychainItems : IKeychainItems
{
    public static readonly NativeKeychainItems Instance = new();

    public int Add(string service, string account, string label, byte[] value) => WithData(value, (cf, data) =>
        Sec.ItemAdd(cf.Add(Query(cf, service, account, (Sec.K.AttrLabel, cf.Add(CF.String(label))), (Sec.K.ValueData, data))), 0));

    public int Update(string service, string account, byte[] value) => WithData(value, (cf, data) =>
        Sec.ItemUpdate(cf.Add(Query(cf, service, account)), cf.Add(CF.DictionaryCreate([Sec.K.ValueData], [data]))));

    /// <summary>
    /// Runs <paramref name="call"/> with the key in a mutable CFData, then zeroes the CFData (the caller clears the managed bytes).
    /// </summary>
    private static int WithData(byte[] value, Func<Owned, nint, int> call)
    {
        using var cf = new Owned();
        nint data = 0;
        try
        {
            data = cf.Add(CF.DataCreateMutableCopy(value));
            return call(cf, data);
        }
        finally
        {
            CF.DataZero(data); // the key does not linger in CF's freed memory
        }
    }

    public int Read(string service, string account, out byte[]? value)
    {
        value = null;
        using var cf = new Owned();
        var query = cf.Add(Query(cf, service, account, (Sec.K.ReturnData, CF.BooleanTrue), (Sec.K.MatchLimit, Sec.K.MatchLimitOne)));
        var status = Sec.ItemCopyMatching(query, out var result);
        cf.Add(result);
        // simplification: the CFData Security returns is immutable, so its copy of the key is freed without zeroing; the managed copy is cleared by the store. Retire if CF gains a supported way to clear it.
        if (status == Sec.Success && result != 0 && CF.GetTypeID(result) == CF.DataGetTypeID()) value = CF.DataBytes(result);
        return status;
    }

    public int Delete(string service, string account)
    {
        using var cf = new Owned();
        return Sec.ItemDelete(cf.Add(Query(cf, service, account)));
    }

    public int Accounts(string service, out IReadOnlyList<string>? accounts)
    {
        accounts = null;
        using var cf = new Owned();
        var query = cf.Add(CF.DictionaryCreate(
            [Sec.K.Class, Sec.K.AttrService, Sec.K.AttrSynchronizable, Sec.K.ReturnAttributes, Sec.K.MatchLimit],
            [Sec.K.ClassGenericPassword, cf.Add(CF.String(service)), CF.BooleanFalse, CF.BooleanTrue, Sec.K.MatchLimitAll]));
        var status = Sec.ItemCopyMatching(query, out var result);
        cf.Add(result);
        if (status != Sec.Success || result == 0 || CF.GetTypeID(result) != CF.ArrayGetTypeID()) return status;
        var found = new List<string>();
        var count = CF.ArrayGetCount(result);
        for (nint i = 0; i < count; i++)
        {
            var item = CF.ArrayGetValueAtIndex(result, i);
            if (item == 0 || CF.GetTypeID(item) != CF.DictionaryGetTypeID()) continue;
            var account = CF.DictionaryGetValue(item, Sec.K.AttrAccount); // a CFString (recalled; type-checked here)
            if (account == 0 || CF.GetTypeID(account) != CF.StringGetTypeID()) continue;
            if (CF.ToString(account) is { } text) found.Add(text);
        }
        accounts = found;
        return status;
    }

    public int Find(string service, string account)
    {
        using var cf = new Owned();
        var query = cf.Add(CF.DictionaryCreate(
            [Sec.K.Class, Sec.K.AttrService, Sec.K.AttrAccount, Sec.K.AttrSynchronizable, Sec.K.ReturnAttributes, Sec.K.MatchLimit],
            [Sec.K.ClassGenericPassword, cf.Add(CF.String(service)), cf.Add(CF.String(account)), CF.BooleanFalse, CF.BooleanTrue, Sec.K.MatchLimitOne]));
        var status = Sec.ItemCopyMatching(query, out var result);
        cf.Add(result);
        return status;
    }

    public string Describe(int status) => Sec.Describe(status);

    /// <summary>The base query every per-entry call uses, plus <paramref name="extra"/>: class, service, account, not synchronisable.</summary>
    private static nint Query(Owned cf, string service, string account, params (nint Key, nint Value)[] extra)
    {
        nint[] keys = [Sec.K.Class, Sec.K.AttrService, Sec.K.AttrAccount, Sec.K.AttrSynchronizable, .. extra.Select(e => e.Key)];
        nint[] values = [Sec.K.ClassGenericPassword, cf.Add(CF.String(service)), cf.Add(CF.String(account)), CF.BooleanFalse, .. extra.Select(e => e.Value)];
        return CF.DictionaryCreate(keys, values);
    }

    /// <summary>The CF objects one call created or copied, released together (0 is skipped). kSec* and kCFBoolean* globals are never added.</summary>
    private sealed class Owned : IDisposable
    {
        private readonly List<nint> _objects = [];

        public nint Add(nint cf)
        {
            if (cf != 0) _objects.Add(cf);
            return cf;
        }

        public void Dispose()
        {
            foreach (var cf in _objects) CF.Release(cf);
            _objects.Clear();
        }
    }
}
