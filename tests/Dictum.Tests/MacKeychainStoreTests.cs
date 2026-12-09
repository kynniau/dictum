using System.Diagnostics;
using System.Text;
using Dictum.Mac;
using Dictum.Mac.Interop;
using Dictum.Mac.Shell;
using Dictum.Meetings.Store;
using Dictum.Platform;
using Dictum.Settings;
using Dictum.Windows.Shell;

namespace Dictum.Tests;

/// <summary>
/// The macOS keychain store (src/Dictum.Mac/Shell/KeychainStore.cs) and the team-identity gate in front of it
/// (src/Dictum.Mac/Shell/CodeSignature.cs). The real-keychain tests write scratch items under a service prefix
/// "DictumTest-{guid}/" to the login keychain and delete every one of them in <see cref="Dispose"/>, which then asserts the
/// store lists nothing. The test host is <c>dotnet</c>, not Dictum.app, so these prove the SecItem calls, not the access-control
/// behaviour of a signed or ad-hoc Dictum.app (that is the separate measurement probe). The fake-store contract sibling is
/// MeetingCryptoTests.No_credential_store_means_MeetingsLockedException_and_no_file_written.
/// </summary>
public sealed class MacKeychainStoreTests : IDisposable
{
    private const string Gate = "Set DICTUM_UI_TESTS=1 on a Mac (writes scratch items to the login keychain and deletes them).";
    private const string ValidId = "0123456789ab";

    private readonly string _prefix = $"DictumTest-{Guid.NewGuid():N}/";
    private readonly RecordingLog _log = new();
    private readonly List<(string Variable, string Id)> _written = [];
    private KeychainStore? _store;

    private KeychainStore Store()
    {
        Assert.SkipUnless(OperatingSystem.IsMacOS() && TestEnv.Get("UI_TESTS") == "1", Gate);
        return _store ??= new KeychainStore(_log, _prefix);
    }

    private void Write(string variable, string id, string value)
    {
        _written.Add((variable, id));
        Store().Write(variable, id, value);
    }

    private bool TryCreate(string variable, string id, string value)
    {
        _written.Add((variable, id));
        return Store().TryCreate(variable, id, value);
    }

    public void Dispose()
    {
        if (_store is null) return;
        // Every delete is attempted before anything is asserted, so one failure never leaves the rest in the keychain.
        var failures = new List<string>();
        foreach (var (variable, id) in _written.Append((MeetingKeyring.Variable, "owner")).Distinct())
        {
            try { _store.Delete(variable, id); }
            catch (Exception e) { failures.Add($"{variable}: {e.Message}"); }
        }
        Assert.Empty(failures);
        Assert.Empty(_store.List());
        foreach (var (variable, id) in _written) Assert.Null(_store.Read(variable, id));
        Assert.Null(_store.Read(MeetingKeyring.Variable, "owner"));
    }

    // ---- Everywhere (no native call) ---------------------------------------------------------------------------------

    [Fact]
    public void MacKeychain_status_names_and_entry_names_match_the_headers_and_windows()
    {
        Assert.Equal("errSecSuccess", Sec.StatusName(0));
        Assert.Equal("errSecDuplicateItem", Sec.StatusName(-25299));
        Assert.Equal("errSecItemNotFound", Sec.StatusName(-25300));
        Assert.Equal("errSecInteractionNotAllowed", Sec.StatusName(-25308));
        Assert.Equal("errSecMissingEntitlement", Sec.StatusName(-34018));
        Assert.Equal("errSecUserCanceled", Sec.StatusName(-128));
        Assert.Equal("OSStatus 12345", Sec.StatusName(12345));
        Assert.Equal(Sec.DuplicateItem, -25299);
        Assert.Equal(Sec.ItemNotFound, -25300);
        Assert.Equal(2u, Sec.CSSigningInformation);

        Assert.Equal("Dictum/ANTHROPIC_API_KEY", KeychainStore.Service("Dictum/", SecretStore.AnthropicKey));
        // The label Keychain Access shows is the target name Credential Manager shows on Windows.
        Assert.Equal(CredentialManagerStore.Target(SecretStore.AnthropicKey, ValidId), KeychainStore.Label("Dictum/", SecretStore.AnthropicKey, ValidId));
        Assert.Equal("macOS Keychain", KeychainStore.PROPOSED_Name);
    }

    [Fact]
    public void MacKeychain_only_item_not_found_means_no_entry_and_a_refusal_locks_the_store()
    {
        Assert.Equal(KeychainStore.Outcome.Success, KeychainStore.Classify(0));
        Assert.Equal(KeychainStore.Outcome.NotFound, KeychainStore.Classify(-25300)); // errSecItemNotFound
        foreach (var refused in new[] { -25308, -25293, -128, -25299, -34018, 12345 }) // InteractionNotAllowed, AuthFailed, UserCanceled, DuplicateItem, MissingEntitlement, unknown
            Assert.Equal(KeychainStore.Outcome.Refused, KeychainStore.Classify(refused));

        // Read's own step: found, none, and a thrown refusal, never null for a refusal (design D2: a refused owner-key read
        // that looked like no key would re-key Meetings).
        var reader = new KeychainStore(_log, _prefix);
        Assert.True(reader.ReadFound(0, MeetingKeyring.Variable));
        Assert.False(reader.ReadFound(-25300, MeetingKeyring.Variable));
        foreach (var refused in new[] { -25308, -25293, -128 })
        {
            var error = Assert.Throws<CredentialStoreException>(() => reader.ReadFound(refused, MeetingKeyring.Variable));
            Assert.Equal(refused, error.Code);
        }

        // A refusal on a fresh store makes it unavailable without the probe running (no native call) and carries the code.
        var store = new KeychainStore(_log, _prefix);
        var refusal = store.Refused("SecItemCopyMatching", SecretStore.AnthropicKey, -25308);
        Assert.Equal(-25308, refusal.Code);
        Assert.Contains("errSecInteractionNotAllowed", refusal.Message);
        Assert.False(store.Available);
        Assert.Null(store.Name);
        Assert.Throws<CredentialStoreException>(() => store.Write(SecretStore.AnthropicKey, ValidId, "refused"));
        Assert.Contains(_log.Lines, l => l.Level == LogLevel.Warning && l.Message.Contains("errSecInteractionNotAllowed", StringComparison.Ordinal));
    }

    [Fact]
    public void MacKeychain_store_is_on_only_for_dictums_own_team()
    {
        Assert.Equal("PX6W25UNPP", CodeSignature.DictumTeam);
        Assert.Equal((true, (string?)null), CodeSignature.Decide("PX6W25UNPP"));
        Assert.Equal((false, (string?)"Keychain store off: this build is not signed with a team identity"), CodeSignature.Decide(null));
        Assert.Equal((false, (string?)"Keychain store off: this build is not signed with Dictum's team identity (team UBF8T346G9 present)"), CodeSignature.Decide("UBF8T346G9"));
    }

    // ---- Every decision over a fake keychain (no native call) ------------------------------------------------------------

    // Values that must never reach a log line or an exception message.
    private static readonly string[] Secrets = ["sk-secret-first-1111", "sk-secret-second-2222", "owner-key-secret-3333"];

    private KeychainStore Faked(FakeKeychainItems items) => new(_log, _prefix, items);

    [Fact]
    public void MacKeychain_try_create_on_a_duplicate_returns_false_and_never_overwrites()
    {
        var items = new FakeKeychainItems();
        var store = Faked(items);
        Assert.True(store.TryCreate(MeetingKeyring.Variable, "owner", Secrets[0]));
        Assert.False(store.TryCreate(MeetingKeyring.Variable, "owner", Secrets[1]));
        Assert.Equal(Secrets[0], store.Read(MeetingKeyring.Variable, "owner"));
        Assert.Equal(["Add", "Add", "Read"], items.Calls); // no Update after errSecDuplicateItem
        Assert.True(store.Available); // a duplicate is an answer, not a refusal
        Assert.DoesNotContain(_log.Lines, l => l.Level >= LogLevel.Warning);
        AssertNoSecretLogged();
    }

    [Fact]
    public void MacKeychain_try_create_refusal_throws_and_locks_the_store()
    {
        var items = new FakeKeychainItems();
        items.Force("Add", -25308); // errSecInteractionNotAllowed
        var store = Faked(items);
        var error = Assert.Throws<CredentialStoreException>(() => store.TryCreate(MeetingKeyring.Variable, "owner", Secrets[2]));
        Assert.Equal(-25308, error.Code);
        Assert.False(store.Available);
        Assert.Empty(items.Entries);
        AssertNoSecretLogged(error);
    }

    [Fact]
    public void MacKeychain_write_adds_then_updates_a_duplicate_then_adds_again_if_it_vanished()
    {
        var items = new FakeKeychainItems();
        var store = Faked(items);
        store.Write(SecretStore.AnthropicKey, ValidId, Secrets[0]);
        Assert.Equal(["Add"], items.Calls);
        Assert.Equal(KeychainStore.Label(_prefix, SecretStore.AnthropicKey, ValidId), items.Entries[(KeychainStore.Service(_prefix, SecretStore.AnthropicKey), ValidId)].Label);

        items.Calls.Clear();
        store.Write(SecretStore.AnthropicKey, ValidId, Secrets[1]);
        Assert.Equal(["Add", "Update"], items.Calls);
        Assert.Equal(Secrets[1], store.Read(SecretStore.AnthropicKey, ValidId));

        // Deleted between the Add and the Update: one more Add, which succeeds.
        items.Calls.Clear();
        items.Force("Add", Sec.DuplicateItem);
        items.Force("Update", Sec.ItemNotFound);
        store.Write(SecretStore.OpenAiKey, ValidId, Secrets[2]);
        Assert.Equal(["Add", "Update", "Add"], items.Calls);
        Assert.Equal(Secrets[2], store.Read(SecretStore.OpenAiKey, ValidId));

        Assert.True(store.Available);
        Assert.DoesNotContain(_log.Lines, l => l.Level >= LogLevel.Warning);
        AssertNoSecretLogged();
    }

    [Fact]
    public void MacKeychain_write_refusal_names_the_call_that_failed_and_locks_the_store()
    {
        var items = new FakeKeychainItems();
        var store = Faked(items);
        store.Write(SecretStore.AnthropicKey, ValidId, Secrets[0]);
        items.Force("Update", -25293); // errSecAuthFailed
        var error = Assert.Throws<CredentialStoreException>(() => store.Write(SecretStore.AnthropicKey, ValidId, Secrets[1]));
        Assert.Equal(-25293, error.Code);
        Assert.StartsWith("SecItemUpdate failed", error.Message, StringComparison.Ordinal);
        Assert.Contains(_log.Lines, l => l.Level == LogLevel.Warning && l.Message.Contains("SecItemUpdate", StringComparison.Ordinal) && l.Message.Contains("errSecAuthFailed", StringComparison.Ordinal));
        Assert.Equal(Secrets[0], items.Entries[(KeychainStore.Service(_prefix, SecretStore.AnthropicKey), ValidId)].Value); // unchanged
        Assert.False(store.Available);
        AssertNoSecretLogged(error);
    }

    [Fact]
    public void MacKeychain_read_is_null_only_for_not_found_and_a_refusal_is_never_no_key()
    {
        var items = new FakeKeychainItems();
        var store = Faked(items);
        Assert.Null(store.Read(MeetingKeyring.Variable, "owner")); // errSecItemNotFound
        Assert.True(store.Available);

        foreach (var refused in new[] { -25308, -25293, -128 })
        {
            items.Force("Read", refused);
            var error = Assert.Throws<CredentialStoreException>(() => store.Read(MeetingKeyring.Variable, "owner"));
            Assert.Equal(refused, error.Code);
        }
        Assert.False(store.Available);
        Assert.Contains(_log.Lines, l => l.Level == LogLevel.Warning && l.Message.Contains("errSecInteractionNotAllowed", StringComparison.Ordinal));

        // Success that is not data is a failure too, never a value or "no key".
        var odd = new FakeKeychainItems { ReadReturnsNoData = true };
        var other = Faked(odd);
        other.Write(SecretStore.AnthropicKey, ValidId, Secrets[0]);
        Assert.Throws<CredentialStoreException>(() => other.Read(SecretStore.AnthropicKey, ValidId));
        Assert.False(other.Available);
        AssertNoSecretLogged();
    }

    [Fact]
    public void MacKeychain_delete_of_a_missing_item_is_false_not_a_failure_and_a_refusal_throws()
    {
        var items = new FakeKeychainItems();
        var store = Faked(items);
        store.Write(SecretStore.GroqKey, ValidId, Secrets[0]);
        Assert.True(store.Delete(SecretStore.GroqKey, ValidId));
        Assert.False(store.Delete(SecretStore.GroqKey, ValidId)); // errSecItemNotFound
        Assert.True(store.Available);
        Assert.DoesNotContain(_log.Lines, l => l.Level >= LogLevel.Warning);

        items.Force("Delete", -25308);
        var error = Assert.Throws<CredentialStoreException>(() => store.Delete(SecretStore.GroqKey, ValidId));
        Assert.Equal(-25308, error.Code);
        Assert.False(store.Available);
    }

    [Fact]
    public void MacKeychain_list_skips_not_found_keeps_valid_ids_and_throws_on_a_refusal()
    {
        var items = new FakeKeychainItems();
        var store = Faked(items);
        Assert.Empty(store.List()); // every variable errSecItemNotFound
        store.Write(SecretStore.AnthropicKey, ValidId, Secrets[0]);
        store.Write(SecretStore.AnthropicKey, "not-an-id", Secrets[1]);
        store.Write(MeetingKeyring.Variable, "owner", Secrets[2]); // never listed
        Assert.Equal([(SecretStore.AnthropicKey, ValidId)], store.List());
        Assert.True(store.Available);

        items.Force("Accounts", -25308);
        var error = Assert.Throws<CredentialStoreException>(() => store.List());
        Assert.Equal(-25308, error.Code);
        Assert.False(store.Available);

        var odd = new FakeKeychainItems { AccountsReturnsNoList = true };
        var other = Faked(odd);
        other.Write(SecretStore.AnthropicKey, ValidId, Secrets[0]);
        Assert.Throws<CredentialStoreException>(() => other.List());
        Assert.False(other.Available);
        AssertNoSecretLogged(error);
    }

    [Fact]
    public void MacKeychain_one_refusal_is_logged_and_makes_writes_refuse_without_a_keychain_call()
    {
        var items = new FakeKeychainItems();
        var store = Faked(items);
        Assert.True(store.Available);
        items.Force("Read", -25308);
        Assert.Throws<CredentialStoreException>(() => store.Read(SecretStore.AnthropicKey, ValidId));
        Assert.Single(_log.Lines, l => l.Level == LogLevel.Warning);
        Assert.False(store.Available);
        Assert.Null(store.Name);

        items.Calls.Clear();
        Assert.Throws<CredentialStoreException>(() => store.Write(SecretStore.AnthropicKey, ValidId, Secrets[0]));
        Assert.Throws<CredentialStoreException>(() => store.TryCreate(MeetingKeyring.Variable, "owner", Secrets[2]));
        Assert.Empty(items.Calls);
        Assert.Empty(items.Entries);
        AssertNoSecretLogged();
    }

    [Fact]
    public void MacKeychain_availability_probe_refusal_or_missing_framework_is_logged_and_unavailable()
    {
        Assert.True(Faked(new FakeKeychainItems()).Available); // the probe item is not found: the keychain answers

        var refusing = new FakeKeychainItems();
        refusing.Force("Find", -25308);
        var store = Faked(refusing);
        Assert.False(store.Available);
        Assert.Null(store.Name);
        Assert.Contains(_log.Lines, l => l.Level == LogLevel.Warning && l.Message.Contains("availability check", StringComparison.Ordinal) && l.Message.Contains("errSecInteractionNotAllowed", StringComparison.Ordinal));

        var missing = new FakeKeychainItems { FindThrows = new DllNotFoundException("Security") };
        Assert.False(Faked(missing).Available);
        Assert.Contains(_log.Lines, l => l.Level == LogLevel.Warning && l.Message.Contains("DllNotFoundException", StringComparison.Ordinal));
    }

    private void AssertNoSecretLogged(Exception? error = null)
    {
        foreach (var secret in Secrets)
        {
            Assert.DoesNotContain(_log.Lines, l => l.Message.Contains(secret, StringComparison.Ordinal));
            if (error is not null) Assert.DoesNotContain(secret, error.Message, StringComparison.Ordinal);
        }
    }

    // ---- On a Mac ----------------------------------------------------------------------------------------------------

    [Fact]
    public void MacKeychain_signature_gate_agrees_with_codesign_and_decides_the_store()
    {
        Assert.SkipUnless(OperatingSystem.IsMacOS(), "macOS only (Security.framework, codesign).");
        var team = CodeSignature.TeamIdentifier(_log);
        var expected = CodesignTeam(Environment.ProcessPath!);
        // The test host's own signature decides: the Microsoft-built dotnet host carries a team identifier, an ad-hoc one does not.
        Assert.Equal(expected, team);

        var log = new RecordingLog();
        using var platform = new MacPlatform(log, Path.GetTempPath());
        var (on, offLine) = CodeSignature.Decide(team);
        if (on)
        {
            Assert.IsType<KeychainStore>(platform.Credentials);
            Assert.DoesNotContain(log.Lines, l => l.Message.StartsWith("Keychain store off", StringComparison.Ordinal));
        }
        else
        {
            // The test host is never Dictum's team (an ad-hoc apphost, or Microsoft's dotnet host).
            Assert.Same(NoCredentialStore.Instance, platform.Credentials);
            Assert.Single(log.Lines, l => l.Message == offLine);
        }
    }

    /// <summary>The TeamIdentifier codesign reports for a binary; null for "not set" or an unsigned binary.</summary>
    private static string? CodesignTeam(string path)
    {
        var info = new ProcessStartInfo("/usr/bin/codesign") { RedirectStandardError = true, RedirectStandardOutput = true, UseShellExecute = false };
        foreach (var argument in new[] { "-dv", "--verbose=2", path }) info.ArgumentList.Add(argument);
        using var process = Process.Start(info)!;
        var text = process.StandardError.ReadToEnd() + process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        var line = text.Split('\n').FirstOrDefault(l => l.StartsWith("TeamIdentifier=", StringComparison.Ordinal));
        var value = line?["TeamIdentifier=".Length..].Trim();
        return value is null or "" or "not set" ? null : value;
    }

    [Fact]
    public void MacKeychain_is_available_on_a_signed_in_Mac()
    {
        var store = Store();
        Assert.True(store.Available);
        Assert.Equal(KeychainStore.PROPOSED_Name, store.Name);
        Assert.DoesNotContain(_log.Lines, l => l.Level >= LogLevel.Warning);
    }

    [Fact]
    public void MacKeychain_write_then_read_returns_the_same_value()
    {
        Write(SecretStore.AnthropicKey, ValidId, "clé-🔑 test value");
        Assert.Equal("clé-🔑 test value", Store().Read(SecretStore.AnthropicKey, ValidId));
        Assert.DoesNotContain(_log.Lines, l => l.Level >= LogLevel.Warning);
    }

    [Fact]
    public void MacKeychain_write_twice_replaces_the_value()
    {
        Write(SecretStore.OpenAiKey, ValidId, "first");
        Write(SecretStore.OpenAiKey, ValidId, "second");
        Assert.Equal("second", Store().Read(SecretStore.OpenAiKey, ValidId));
        Assert.Single(Store().List());
    }

    [Fact]
    public void MacKeychain_try_create_writes_a_new_entry()
    {
        Assert.True(TryCreate(SecretStore.AnthropicKey, ValidId, "created"));
        Assert.Equal("created", Store().Read(SecretStore.AnthropicKey, ValidId));
        Assert.DoesNotContain(_log.Lines, l => l.Level >= LogLevel.Warning);
    }

    [Fact]
    public void MacKeychain_try_create_leaves_an_existing_entry_unchanged()
    {
        Assert.True(TryCreate(SecretStore.OpenAiKey, ValidId, "first"));
        Assert.False(TryCreate(SecretStore.OpenAiKey, ValidId, "second"));
        Assert.Equal("first", Store().Read(SecretStore.OpenAiKey, ValidId));
        Assert.Single(Store().List());
        Assert.True(Store().Available); // errSecDuplicateItem is an answer, not a refusal
        Assert.DoesNotContain(_log.Lines, l => l.Level >= LogLevel.Warning);
    }

    [Fact]
    public void MacKeychain_delete_removes_and_reports()
    {
        Write(SecretStore.GroqKey, ValidId, "to delete");
        Assert.True(Store().Delete(SecretStore.GroqKey, ValidId));
        Assert.Null(Store().Read(SecretStore.GroqKey, ValidId));
        Assert.False(Store().Delete(SecretStore.GroqKey, ValidId));
    }

    [Fact]
    public void MacKeychain_read_of_a_missing_item_is_null()
    {
        Assert.Null(Store().Read(SecretStore.GeminiKey, "abcdefabcdef"));
        Assert.True(Store().Available); // not-found is not a failure
    }

    [Fact]
    public void MacKeychain_list_names_only_valid_dictum_entries()
    {
        Write(SecretStore.AnthropicKey, ValidId, "listed");
        Write(SecretStore.SpeechKey, "ba9876543210", "listed too");
        Write(SecretStore.AnthropicKey, "not-an-id", "never listed"); // not a stored-key id
        Write(MeetingKeyring.Variable, "owner", "never listed"); // not a variable Dictum lists
        var listed = Store().List().OrderBy(e => e.Variable, StringComparer.Ordinal).ToList();
        Assert.Equal([(SecretStore.AnthropicKey, ValidId), (SecretStore.SpeechKey, "ba9876543210")], listed);
    }

    [Fact]
    public void MacKeychain_meeting_keyring_creates_then_rereads_the_owner_key()
    {
        var first = new MeetingKeyring(Store()).OwnerKey();
        Assert.Equal(32, first.Length);
        Assert.Equal(Convert.ToBase64String(first), Store().Read(MeetingKeyring.Variable, "owner"));
        Assert.Equal(first, new MeetingKeyring(Store()).OwnerKey());
        Assert.Empty(Store().List()); // the owner key is never listed
    }
}

/// <summary>
/// An in-memory keychain behind <see cref="IKeychainItems"/>, keyed by service and account, with SecItem's statuses: Add of an
/// existing entry is errSecDuplicateItem, Update/Read/Delete of a missing one and Accounts of an empty service are
/// errSecItemNotFound. <see cref="Force"/> makes the next call of that name return a status with no effect.
/// </summary>
internal sealed class FakeKeychainItems : IKeychainItems
{
    private readonly Queue<(string Call, int Status)> _forced = new();

    public Dictionary<(string Service, string Account), (string Label, string Value)> Entries { get; } = [];

    public List<string> Calls { get; } = [];

    public bool ReadReturnsNoData { get; init; }

    public bool AccountsReturnsNoList { get; init; }

    public Exception? FindThrows { get; init; }

    public void Force(string call, int status) => _forced.Enqueue((call, status));

    private bool Forced(string call, out int status)
    {
        Calls.Add(call);
        if (_forced.TryPeek(out var next) && next.Call == call)
        {
            status = _forced.Dequeue().Status;
            return true;
        }
        status = 0;
        return false;
    }

    public int Add(string service, string account, string label, byte[] value)
    {
        if (Forced("Add", out var status)) return status;
        if (Entries.ContainsKey((service, account))) return Sec.DuplicateItem;
        Entries[(service, account)] = (label, Encoding.UTF8.GetString(value)); // a copy: the store clears its bytes
        return Sec.Success;
    }

    public int Update(string service, string account, byte[] value)
    {
        if (Forced("Update", out var status)) return status;
        if (!Entries.TryGetValue((service, account), out var entry)) return Sec.ItemNotFound;
        Entries[(service, account)] = (entry.Label, Encoding.UTF8.GetString(value));
        return Sec.Success;
    }

    public int Read(string service, string account, out byte[]? value)
    {
        value = null;
        if (Forced("Read", out var status)) return status;
        if (!Entries.TryGetValue((service, account), out var entry)) return Sec.ItemNotFound;
        if (!ReadReturnsNoData) value = Encoding.UTF8.GetBytes(entry.Value);
        return Sec.Success;
    }

    public int Delete(string service, string account)
    {
        if (Forced("Delete", out var status)) return status;
        return Entries.Remove((service, account)) ? Sec.Success : Sec.ItemNotFound;
    }

    public int Accounts(string service, out IReadOnlyList<string>? accounts)
    {
        accounts = null;
        if (Forced("Accounts", out var status)) return status;
        var found = Entries.Keys.Where(k => k.Service == service).Select(k => k.Account).ToList();
        if (found.Count == 0) return Sec.ItemNotFound;
        if (!AccountsReturnsNoList) accounts = found;
        return Sec.Success;
    }

    public int Find(string service, string account)
    {
        if (FindThrows is not null) throw FindThrows;
        if (Forced("Find", out var status)) return status;
        return Entries.ContainsKey((service, account)) ? Sec.Success : Sec.ItemNotFound;
    }

    public string Describe(int status) => $"{Sec.StatusName(status)} ({status})";
}
