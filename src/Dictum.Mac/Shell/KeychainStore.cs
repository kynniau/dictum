using System.Text;
using Dictum.Mac.Interop;
using Dictum.Platform;
using Dictum.Settings;

namespace Dictum.Mac.Shell;

/// <summary>
/// API keys and the Meetings owner key in the macOS login keychain (decision D1, 30/10/2026; design D2 and the orchestrator's
/// rulings of 08/11/2026): one generic password per key, service <c>Dictum/{VARIABLE}</c>, account <c>{id}</c>, label
/// <c>Dictum/{VARIABLE}/{id}</c> (the Windows target name, so Keychain Access and Credential Manager show the same name),
/// not synchronisable, the key as UTF-8 bytes. The labels the user typed live in keys.json (<see cref="SecretVault"/>), never here.
/// <para>
/// Deliberately absent from every query: kSecAttrAccessible ("not supported for macOS keychain items, unless the
/// kSecAttrSynchronizable attribute is also present", SecItem.h:185-186), kSecUseDataProtectionKeychain (needs an access-group
/// entitlement Dictum.entitlements does not carry; recalled, measurement M4), access-control keys, and kSecUseAuthenticationUI.
/// The last matters most: its Skip value makes items that need UI "silently skipped" (SecItem.h:1072-1074), so a refused read
/// of the Meetings owner key would look like no key, <see cref="Meetings.Store.MeetingKeyring"/> would mint a new one and
/// overwrite the real one, and every meeting would become unreadable. So <see cref="Read"/> returns null only for
/// errSecItemNotFound and throws for every other failure.
/// </para>
/// <para>
/// Only built by <see cref="MacPlatform"/> when the running binary is signed with a team identity (<see cref="CodeSignature"/>):
/// a legacy keychain item trusts the code that created it, and an ad-hoc signature changes with every build (recalled, to be
/// measured), which would prompt at launch, and D2 allows no prompt.
/// </para>
/// </summary>
internal sealed class KeychainStore : ICredentialStore
{
    /// <summary>The store's name in the self-test, where Windows shows "Windows Credential Manager". Owner to approve the wording.</summary>
    public const string PROPOSED_Name = "macOS Keychain";

    private readonly ILog _log;
    private readonly string _prefix;
    private readonly IKeychainItems _items;
    private readonly Lazy<bool> _probe;
    private volatile bool _failed;

    /// <param name="prefix">The service prefix: "Dictum/" in the app; a scratch prefix in tests so they never touch a real key.</param>
    public KeychainStore(ILog log, string prefix = "Dictum/") : this(log, prefix, NativeKeychainItems.Instance) { }

    /// <param name="items">The SecItem calls: <see cref="NativeKeychainItems"/> in the app, a fake in the tests that pin each decision.</param>
    internal KeychainStore(ILog log, string prefix, IKeychainItems items)
    {
        _log = log;
        _prefix = prefix;
        _items = items;
        _probe = new(Probe);
    }

    /// <summary>The keychain answered an attribute-only lookup of an item Dictum never writes, and no call since has failed unexpectedly.</summary>
    public bool Available => !_failed && _probe.Value;

    public string? Name => Available ? PROPOSED_Name : null;

    /// <summary>The service an entry is stored under.</summary>
    internal static string Service(string prefix, string variable) => prefix + variable;

    /// <summary>The label Keychain Access shows: the Windows target name.</summary>
    internal static string Label(string prefix, string variable, string id) => $"{prefix}{variable}/{id}";

    public void Write(string variable, string id, string value) => WithKey(variable, id, value, (service, bytes) =>
    {
        var call = "SecItemAdd";
        var status = _items.Add(service, id, Label(_prefix, variable, id), bytes);
        if (status == Sec.DuplicateItem)
        {
            call = "SecItemUpdate";
            status = _items.Update(service, id, bytes);
            if (status == Sec.ItemNotFound)
            {
                // Deleted between the Add and the Update (another Dictum process, or Keychain Access): add once more.
                call = "SecItemAdd";
                status = _items.Add(service, id, Label(_prefix, variable, id), bytes);
            }
        }
        if (status != Sec.Success) throw Refused(call, variable, status);
        return true;
    });

    /// <summary>
    /// Add-only, in one keychain call: SecItemAdd creates the item or returns errSecDuplicateItem, "The specified item already
    /// exists in the keychain" (SecBase.h:352), and this method never follows it with an update, so a second process racing to
    /// create the Meetings owner key gets false and the first key stays (pinned with a fake and by the real-keychain TryCreate
    /// test). Never a read then a write (that is the race this member exists to close). Any other status is a refusal.
    /// </summary>
    public bool TryCreate(string variable, string id, string value) => WithKey(variable, id, value, (service, bytes) =>
    {
        var status = _items.Add(service, id, Label(_prefix, variable, id), bytes);
        if (status == Sec.DuplicateItem) return false;
        if (status != Sec.Success) throw Refused("SecItemAdd", variable, status);
        return true;
    });

    /// <summary>
    /// Runs <paramref name="store"/> with the service and the key as UTF-8 bytes, then clears the bytes (the native side zeroes
    /// its CFData copy). Refuses at once, with no keychain call, when an earlier call failed.
    /// </summary>
    private bool WithKey(string variable, string id, string value, Func<string, byte[], bool> store)
    {
        if (_failed) throw new CredentialStoreException("The macOS Keychain refused an earlier call this session; nothing was written.");
        var bytes = Encoding.UTF8.GetBytes(value);
        try
        {
            return store(Service(_prefix, variable), bytes);
        }
        finally
        {
            Array.Clear(bytes);
        }
    }

    public string? Read(string variable, string id)
    {
        var status = _items.Read(Service(_prefix, variable), id, out var bytes);
        try
        {
            if (!ReadFound(status, variable)) return null;
            if (bytes is null) throw Unexpected("SecItemCopyMatching", variable, "something other than data");
            return Encoding.UTF8.GetString(bytes);
        }
        finally
        {
            if (bytes is not null) Array.Clear(bytes);
        }
    }

    public bool Delete(string variable, string id)
    {
        var status = _items.Delete(Service(_prefix, variable), id);
        return Classify(status) switch
        {
            Outcome.Success => true,
            Outcome.NotFound => false,
            _ => throw Refused("SecItemDelete", variable, status),
        };
    }

    /// <summary>
    /// Every entry under a variable Dictum reads (<see cref="SecretStore.KeyNames"/>) with an id <see cref="SecretVault"/> makes;
    /// attributes only (no kSecReturnData), so no value is decrypted. SecItem has no "service begins with" match (recalled), hence
    /// one query per variable. The Meetings owner key is under a variable outside that list and its id is not a stored-key id, so
    /// it is never listed, as on Windows.
    /// </summary>
    public IReadOnlyList<(string Variable, string Id)> List()
    {
        var found = new List<(string, string)>();
        foreach (var variable in SecretStore.KeyNames)
        {
            var status = _items.Accounts(Service(_prefix, variable), out var accounts);
            var outcome = Classify(status);
            if (outcome == Outcome.NotFound) continue;
            if (outcome == Outcome.Refused) throw Refused("SecItemCopyMatching", variable, status);
            if (accounts is null) throw Unexpected("SecItemCopyMatching", variable, "something other than a list");
            foreach (var id in accounts)
                if (StoredKeyId.IsValid(id)) found.Add((variable, id));
        }
        return found;
    }

    /// <summary>Not-found or found both mean the keychain answers; anything else is logged and the store is unavailable for this process.</summary>
    private bool Probe()
    {
        try
        {
            var status = _items.Find(_prefix + ".probe", "available");
            if (Classify(status) != Outcome.Refused) return true;
            _log.Warn($"Keychain: the availability check returned {_items.Describe(status)}; the credential store is unavailable.");
            return false;
        }
        catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException)
        {
            _log.Warn($"Keychain: Security.framework could not be loaded ({e.GetType().Name}); the credential store is unavailable.");
            return false;
        }
    }

    /// <summary>What a SecItem status means to the store. Only errSecItemNotFound is "no entry"; every other failure, including
    /// errSecInteractionNotAllowed, errSecAuthFailed and errSecUserCanceled, is a refusal, never "no entry" (design D2: a refused
    /// owner-key read that looked like no key would re-key Meetings). No native call.</summary>
    internal enum Outcome { Success, NotFound, Refused }

    internal static Outcome Classify(int status) => status switch
    {
        Sec.Success => Outcome.Success,
        Sec.ItemNotFound => Outcome.NotFound,
        _ => Outcome.Refused,
    };

    /// <summary>Read's status step: true for an entry, false for none, and a thrown refusal for anything else. No native call.</summary>
    internal bool ReadFound(int status, string variable) => Classify(status) switch
    {
        Outcome.Success => true,
        Outcome.NotFound => false,
        _ => throw Refused("SecItemCopyMatching", variable, status),
    };

    /// <summary>
    /// Logs the refusal (the call, the service and the status name; never a value, label or id), marks the store unavailable
    /// for the rest of the process, and returns the exception to throw. Status names only, no native call (the system's message
    /// text is left out so this stays pure).
    /// </summary>
    internal CredentialStoreException Refused(string call, string variable, int status)
    {
        _failed = true;
        var described = $"{Sec.StatusName(status)} ({status})";
        _log.Warn($"Keychain: {call} on {Service(_prefix, variable)} returned {described}; the credential store is unavailable.");
        return new CredentialStoreException($"{call} failed: {described}.", status);
    }

    private CredentialStoreException Unexpected(string call, string variable, string what)
    {
        _failed = true;
        _log.Warn($"Keychain: {call} on {Service(_prefix, variable)} returned {what}; the credential store is unavailable.");
        return new CredentialStoreException($"{call} returned {what}.");
    }
}
