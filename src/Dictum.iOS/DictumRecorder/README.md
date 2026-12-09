# Dictum Recorder (iPhone)

A small SwiftUI app that records a meeting on an iPhone, encrypts the sound as it is captured, and seals it into a
`.dictum` bundle that you move to your computer and import into Dictum. The app sends nothing anywhere.

Status: spike (v2-iphone). Not reviewed for release.

## Open and build

1. Open `src/Dictum.iOS/DictumRecorder/DictumRecorder.xcodeproj` in Xcode.
2. Xcode resolves the local package `../DictumBundle` (the bundle format and encryption) automatically.
3. Choose the `DictumRecorder` scheme.

Command-line check (no signing):

```
xcodebuild -project src/Dictum.iOS/DictumRecorder/DictumRecorder.xcodeproj -scheme DictumRecorder \
  -destination 'generic/platform=iOS Simulator' CODE_SIGNING_ALLOWED=NO build
```

## Sign and run on your iPhone

1. Xcode → Settings → Accounts → sign in with your Apple ID.
2. Select the team. The project is set to team `PX6W25UNPP` with automatic signing; change it under the target's
   Signing & Capabilities if your team differs.
3. Connect the iPhone with a cable. On the phone, tap Trust when asked.
4. On the phone, turn on Developer Mode (Settings → Privacy & Security → Developer Mode), then restart it when asked.
5. In Xcode, pick the phone as the run destination and press Run.
6. On first use of Start, the phone asks for microphone access. Allow it.

Recording keeps going with the screen locked (background audio mode). The sealed file is shown in
Files → On My iPhone → Dictum Recorder, and can be sent with the share button.

## Proposed values to confirm

- Bundle identifier `com.kynni.dictum.recorder` is PROPOSED. Change `PRODUCT_BUNDLE_IDENTIFIER` in the project if
  needed.
- The microphone permission text in `Info.plist` (`NSMicrophoneUsageDescription`) is PROPOSED.
- Every new on-screen string is a `PROPOSED_` constant in `DictumRecorder/Text.swift`. `APPROVED_` constants there are
  copied unchanged from the approved desktop copy and must not be reworded.

## App Store submission question (not verified)

The app uses encryption (AES-256-GCM and PBKDF2-HMAC-SHA256, through `DictumBundle`). `ITSAppUsesNonExemptEncryption` is
deliberately NOT set in `Info.plist`. Before any TestFlight or App Store upload, check Apple's current export
compliance rules and whether this use is exempt or needs documentation. This has not been checked.

## On-device transcript (experimental)

A switch on the "Before you record" screen, "Experimental: transcribe on this device", default off (the same stored setting as in Settings). It is shown only on iOS 26 or
later when Apple's Speech framework reports `SpeechTranscriber.isAvailable` and a supported English locale.

What it does:

- Turning the switch on asks for speech-recognition permission, picks a locale (`en_AU`, else `en_US`, else the first
  supported English locale), and checks whether Apple's speech model for it is installed.
- If the model is missing, the first screen says so and offers "Download the speech model". That button is the only
  place a download can start, and it needs the internet. Start stays disabled with the switch on until the model is
  installed. The seconds the download took are measured with `ContinuousClock`.
- While recording, the tap's original buffer (before the 16 kHz conversion) also goes to `SpeechAnalyzer` through a
  separate `AVAudioConverter`. Finalised words show in the primary colour; words still being recognised show in the
  secondary colour and italic.
- After sealing, the end-of-meeting review (see below) shows the full transcript with a Copy button and an "Experiment facts" box: locale used; the
  speech model outcome (already on the device, installed on request with the seconds, or no installation request
  needed) and the `AssetInventory` status the switch found before Start; seconds from Stop to the last final result;
  `ProcessInfo.thermalState` at Stop; and whether it transcribed with networking off (an `NWPathMonitor` that only
  observes the path from Start to Stop and makes no requests: "Yes" when no path was ever `.satisfied`).

What it never does:

- It never writes the transcript to disk in any form, and the `.dictum` bundle never gains a transcript entry.
  `SealWriter.swift` and every call into `DictumBundle` are unchanged.
- It never sends the transcript anywhere. Copy puts it on the general pasteboard only when you tap it.
- It never downloads anything during a recording. If the model is missing when recording starts, the status line says
  the transcript is not available and the recording carries on.
- With the switch off, `AudioCapture` gets no second sink and the recording path is unchanged.
- Done clears the transcript and the facts from memory and turns the switch off in memory; the stored Settings value
  (on or off, nothing else) turns it back on for the next meeting.

How to test:

1. On an iOS 26 or later device, turn the switch on and allow speech recognition.
2. If asked, download the speech model while online. Note the seconds in the facts box later.
3. Turn on airplane mode (with Wi-Fi off too). Record, speak, then stop and seal.
4. Check words appeared while recording, the transcript and facts show after sealing, and the bundle imports into
   Dictum as before, with no transcript inside it.
5. Tap Done and check the transcript is gone. Record once more with the switch off and compare the bundle with one
   made before this change.

Speech API names that compiled against the iOS 27.2 SDK (Xcode 27.2): `SpeechTranscriber(locale:transcriptionOptions:
reportingOptions:attributeOptions:)` with `.volatileResults`, `SpeechTranscriber.isAvailable`,
`SpeechTranscriber.supportedLocales`, `SpeechTranscriber.supportedLocale(equivalentTo:)`, `SpeechAnalyzer(modules:)`,
`SpeechAnalyzer.bestAvailableAudioFormat(compatibleWith:)`, `AnalyzerInput(buffer:)`, `analyzer.start(inputSequence:)`,
`finalizeAndFinishThroughEndOfInput()`, `cancelAndFinishNow()`, `transcriber.results` with `result.text` and
`result.isFinal`, `AssetInventory.status(forModules:)`, `AssetInventory.assetInstallationRequest(supporting:)`,
`AssetInstallationRequest.downloadAndInstall()` and `.progress`. Speech permission uses
`SFSpeechRecognizer.requestAuthorization`; the SDK interface for `SpeechAnalyzer` does not say whether it needs that
permission, so it is asked as a precaution.

Not measured or not verified:

- Peak memory is not measured.
- Nothing has been run on a device: availability on iOS 27.2, the model download, airplane-mode behaviour, latency,
  accuracy and thermal effect are all unverified.
- Whether the speech permission is actually required, and whether listing supported locales at launch touches the
  network, are not verified.
- Audio that arrives before the analyzer is ready is dropped, so the first moment of speech may be missing.

## Speaker identification (experimental, with the on-device transcript)

With the transcript switch on, after Stop and after the last final words, the review screen labels each line of the
transcript "Other 1", "Other 2" and so on (`APPROVED_Other`, copied from the desktop). It follows the desktop's own rule
(`src/Dictum.Core/Meetings/Speakers/SpeakerSeparator.cs`, `SpeakerClustering.cs`, `MeetingSpeakers.SpeakerOf`), ported
in `DictumRecorder/SpeakerLabels.swift`:

- Segments: each final Apple result, timed by the min start and max end of its runs' `audioTimeRange` (the transcriber
  is created with `attributeOptions: [.audioTimeRange]`), else the result's own `range`. With no time range at all, one
  segment covers the whole recording.
- Windows: 2 s every 1 s, a tail window at the segment's end, one window for a segment of 1.5 to 2 s, none below 1.5 s.
- Voice prints: CAM++ (`3dspeaker_speech_campplus_sv_en_voxceleb_16k.onnx`) through the sherpa-onnx 2.0.1 C API, on a
  background task, CPU, half the processors (1 to 4), as on the desktop.
- Clustering: agglomerative on cosine distance. Each segment takes the majority speaker of its windows (a tie goes to the
  earliest window); speakers are numbered by first appearance; a segment with no window takes the turn it overlaps most,
  else the nearest within 1 s.
- Parameters: all in one struct, `SpeakerParameters`. `.desktop` is the desktop's rule exactly (windows 2/1/1.5 s,
  complete linkage, threshold `MeetingSpeakers.DefaultThreshold` = 0.5, one vector per window). `.current`, which the
  beta runs, is interim (coordinator, 08/11/2026, pending a sweep): the same windows, `segmentMean` (each segment's
  L2-normalised window voice prints averaged and re-normalised, one vector per segment), average linkage (UPGMA) and
  threshold 0.6. The facts box shows the parameters used, the number of segment vectors, the median, 90th percentile and
  largest distance between vectors, the smallest distance left between clusters at the cut and the largest merge applied.
  Under labelled lines the screen says the labels are a test of the method, not a result.
- Not used: pyannote, sherpa's OfflineSpeakerDiarization (owner decision), and the desktop's owner voice print (the phone
  has none, so the person holding the phone is also an "Other n").

Memory only: while recording, the same 16 kHz PCM the seal writer gets is also copied into memory (capped at 60
minutes, 115,200,000 bytes; the facts box says if the cap was hit). The copy is dropped when the labels are made, and the
labels and facts on Done. Nothing is written to disk and the `.dictum` bundle is unchanged; `SealWriter.swift` and
`DictumBundle` are untouched.

The native library and the model are not in the repository (too large). See `Frameworks/README.md` and
`Models/README.md`. Without them the app builds with a stub and the review screen says the speaker model is not in this
build.

A self-check of the ported rule runs without a device: `SpeakerSelfCheck.run()` (Debug builds only) prints one PASS or
FAIL line per case, the cases being the desktop's own tests in `tests/Dictum.Tests/MeetingSpeakersTests.cs`. To run it
on a Mac: write a `main.swift` with `for line in SpeakerSelfCheck.run() { print(line) }` and build it with
`xcrun swiftc -D DEBUG DictumRecorder/SpeakerLabels.swift DictumRecorder/SpeakerSelfCheck.swift main.swift` (outside any sandbox that blocks Swift macros).

Not measured or not verified: accuracy on real voices, the time the voice prints and clustering take on a device, peak
memory, and whether Apple's analyzer time 0 is exactly the first buffer it was given (the offset the PCM copy uses).

## Files

- `DictumRecorder/Text.swift` – every user-facing string.
- `DictumRecorder/AudioCapture.swift` – microphone capture, conversion to 16 kHz mono 16-bit, interruptions and route
  changes.
- `DictumRecorder/SealWriter.swift` – the serial queue that writes to the encrypted session; file locations and
  file protection.
- `DictumRecorder/ContentKeyStore.swift` – the per-meeting content key in the Keychain (this device only, after first
  unlock) until the bundle is sealed.
- `DictumRecorder/RecordingController.swift` – screen state.
- `DictumRecorder/Screens.swift` – the four screens.
- `DictumRecorder/OnDeviceTranscript.swift` – the experimental on-device transcript (memory only).
- `DictumRecorder/SpeakerLabels.swift` – the experimental speaker identification (memory only): the ported desktop rule,
  the voice-print embedder (sherpa-onnx or the stub) and the in-memory PCM copy.
- `DictumRecorder.xcconfig` – the target's base settings: optionally includes `Frameworks/Sherpa.xcconfig`.

## Licence

MIT. Copyright (c) Kynni Pty Ltd.

## Proof-of-concept screens (08/11/2026)

Proof of concept, not a released product. Dictum's colours, radii and mark come only from `site/styles.css` and
`site/dictum.svg` (`Theme.swift`, colour sets and `DictumMark` in `Assets.xcassets`).

- **Home** (`Home.swift`): New meeting, and the sealed `.dictum` files in Documents (name, date, size) with Send and
  Delete (confirmed; deletes that one file). No meeting content is read or shown.
- **Settings** (`SettingsView.swift`, `Settings.swift`): UserDefaults hold only the engine, the transcript and speaker
  switches, the threshold, the meeting type and the summary engine. Only choices that work are listed: the greyed-out
  whisper.cpp and own API key rows were removed for build 5 (10/12/2026), so a release never shows a choice it cannot
  offer. About shows the version and `DICTUM_BUILD_SHA` (set on the xcodebuild command line; "Not stamped"
  otherwise).
- **Review** (`Review.swift`), after Stop when the transcript ran: the recording is already sealed. Speaker naming,
  Fewer / More speakers (the desktop's 0.1 step, clamped 0.1 to 0.9, re-clustering the voice prints kept in memory,
  no new embedding), an on-device summary with FoundationModels' `SystemLanguageModel.default` only
  (`OnDeviceSummary.swift`; never Private Cloud Compute), who does what, and "Everyone confirmed" (time shown on screen,
  never saved).
- **Compose email** (`ComposeEmail.swift`): Mail's compose sheet (MessageUI) filled with the summary and actions, else a
  `mailto:` link. The user sends it from their own mail app; the app sends nothing and keeps no recipient.

With "Keep meetings on this device" off, everything on the review and email screens lives in memory and is cleared on
Done. With it on, see the next section. The bundle is unchanged either way.

## Meetings kept on this device (17/11/2026)

Owner request, 17/11/2026: finished meetings can be reopened later (transcript, summary, actions, email), protected by
Face ID. This supersedes the earlier "memory only" rule for the beta. Setting: Settings → "Keep meetings on this
device", default on. Off behaves as before (key deleted at seal, nothing kept).

How it works (`LibraryStore.swift`, `MeetingDetail.swift`, `LibraryTranscribe.swift`):

- **Key.** At Start the per-meeting key goes into the crash-recovery Keychain item as before
  (`com.kynni.dictum.recorder.contentkey`, after first unlock). At seal it is saved as a generic password, service
  `com.kynni.dictum.recorder.library`, account = meeting id hex, with `kSecAttrAccessControl` from
  `SecAccessControlCreateWithFlags(nil, kSecAttrAccessibleWhenUnlockedThisDeviceOnly, .userPresence, nil)`,
  `kSecAttrSynchronizable` false; the recovery item is then deleted. The controller keeps the key in memory until Done
  so the record is written without a second prompt, then zeroes it.
- **Opening.** `LAContext.evaluatePolicy(.deviceOwnerAuthentication, …)` (Face ID / Touch ID, passcode fallback), then
  `SecItemCopyMatching` with that context in `kSecUseAuthenticationContext`. The evaluated context is reused for 120 s
  and dropped when the app leaves the foreground (`// simplification:` in `LibraryAuth`). The home list reads only
  Keychain attributes, through a context with `interactionNotAllowed`, so listing never prompts.
- **Audio.** The sealed `.dictum` in Documents stays the audio store. Its entries are sealed under the content key, so
  the app opens its own bundle with the kept key and no code.
- **Record.** `Documents/Library/<meeting-hex>/record.json.enc`: DCTMENC sealed with the content key (identity
  `<meeting-id>/record.json.enc`), JSON with schema version, title, meeting type, start, duration, transcript segments
  (start, end, text, speaker number), speaker names, summary, actions, confirmation time and facts (engine, locale,
  speakers found, threshold). Written minimally at seal, fully at Done, and again after edits on the meeting screen;
  atomic, file protection complete. It is not inside the bundle, so the file a computer imports is unchanged in format.
  `Documents/Library` is visible in the Files app (Documents is shared); its content is ciphertext only.
- **Meeting screen.** Transcript with times and names (rename as in Review; Fewer/More speakers is not offered because
  the voice prints are not kept), editable summary text and "Write the summary on this device", who does what,
  confirmation time (read-only), facts, Compose summary email, Send to computer (`BundleFile.rewrap`: a fresh salt,
  wrap and six-word code each time; the earlier code stops working; payload entries byte-identical), Play recording
  (decrypted into memory and played with `AVAudioPlayer(data:)` from an in-memory WAV; first 60 minutes only), Delete
  meeting (file, record folder and key).
- **Row titles.** A title is encrypted, so a row reads "Meeting on <date>" until that meeting has been opened in this
  foreground session. Duration on a row is estimated from the audio entry's length in the plaintext manifest ("about").
- **Older files.** A `.dictum` with no kept key shows "Sealed — code needed" and "Unlock with the six words"
  (`BundleFile.unlock`); the key is then kept and a minimal record (title, start, duration) made from `meta.json.enc`.
  At launch the app also checks the old crash-recovery service for a leftover key per file and adopts one that opens
  the file. This is expected to find nothing, because the earlier build deleted the key at seal.
- **Transcribe on this device.** For a kept meeting with audio and no transcript: SpeechAnalyzer fed the decrypted PCM
  from memory (no file), then the speaker step. Offered only when the meeting's recorded notice is
  `PROPOSED-ios-2026-11-17-v2`; a meeting recorded under the earlier notice (which said the computer makes transcripts)
  shows a note instead. Never downloads the speech model.
- **Notice.** With keeping on, points 3 and 4 of the phone notice change and the recorded script version is
  `PROPOSED-ios-2026-11-17-v2`; with it off, the earlier points and `PROPOSED-ios-2026-11-08-v1` stay. A recovered
  meeting is kept only when its recorded notice is v2.

Only a real device can verify: the Face ID prompt and passcode fallback, the access-control behaviour of the Keychain
item (including whether the attributes-only listing works without a prompt), playback, transcribing from memory, and
that the PC imports a re-wrapped file with its new code. None of these has been run.
