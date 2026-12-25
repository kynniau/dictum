namespace Dictum.UI.Views.Meetings;

// The PROPOSED_ strings added for 1.5.1 (pill labels, headphones tip, summaries screens) were APPROVED by the owner 07/11/2026 00:30 AEDT (.demo-preview/approve-1.5.1-wording.md): do not reword.
internal static class MeetingsText
{
    // APPROVED 07/11/2026 (owner, round 1 rows 1-12): do not reword.
    public const string APPROVED_MoveToAnotherDevice = "Move to another device";
    public const string APPROVED_ImportBundle = "Import a .dictum file";
    public const string APPROVED_TransferCode = "Transfer code";
    public const string APPROVED_CopyCode = "Copy the code";
    public const string APPROVED_BundleNeedsCode = "The file is useless without this code.";
    public const string APPROVED_SendCodeSeparately = "Send the code another way than the file.";
    public const string APPROVED_BundleInfo = "{0} files · {1:N0} bytes · {2} · Dictum {3}";
    public const string APPROVED_CodeWord = "Transfer code word {0}";
    public const string APPROVED_CheckBundle = "Check the meeting";
    public const string APPROVED_BundleFailed = "The meeting could not be imported. Check the transfer code and the .dictum file.";
    public const string APPROVED_Done = "Done";
    public const string APPROVED_BundleSlug = "meeting";
    public const string PROPOSED_SummaryModel = "Summary model";
    public const string PROPOSED_DefaultSummaryModel = "Use the clean-up model, or the recommended model";
    public const string PROPOSED_ModelMissing = "This summary model is not installed. Open Settings > Models to download it.";
    public const string PROPOSED_OpenModels = "Open Settings > Models";
    public const string PROPOSED_ModelLoading = "Loading the summary model…";
    public const string PROPOSED_ModelLoadFailed = "The summary model could not load within two minutes. Try again or choose another model in Settings > Meetings.";
    public const string PROPOSED_LocalSummaryModel = "Summary model on this computer: {0}";
    public const string PROPOSED_CurrentSummaryModel = "Model for new summaries: {0}";
    public const string PROPOSED_ModelNotRecorded = "Model not recorded";
    public const string PROPOSED_SummaryTypes = "Summary types";
    public const string PROPOSED_BuiltinType = "{0} (built-in, read-only)";
    public const string PROPOSED_NewType = "New summary type";
    public const string PROPOSED_EditType = "Edit summary type";
    public const string PROPOSED_DeleteType = "Delete summary type";
    public const string PROPOSED_DeleteTypeQuestion = "Delete this summary type? Existing summaries will stay.";
    public const string PROPOSED_TypeName = "Name";
    public const string PROPOSED_TypeInstructions = "Instructions";
    public const string PROPOSED_TypeFileCaption = "Your summary types are Markdown files in the config folder's meetings/summary-types folder. You can edit them in Notepad. Figures still require verbatim transcript quotes with time and channel; only headings and list items are allowed, with no HTML.";
    public const string PROPOSED_NewSummary = "New summary";
    public const string PROPOSED_SummaryList = "Saved summaries";
    public const string PROPOSED_SummaryRow = "{0} · {1} · {2:g}";
    public const string PROPOSED_EditSummary = "Edit summary";
    public const string PROPOSED_SummaryEditor = "Summary text";
    public const string PROPOSED_SaveSummary = "Save summary";
    public const string PROPOSED_SaveType = "Save summary type";
    public const string PROPOSED_ShowOriginal = "Show original";
    public const string PROPOSED_ShowEdited = "Show edited summary";
    public const string PROPOSED_DeleteSummary = "Delete summary";
    public const string PROPOSED_DeleteSummaryQuestion = "Delete this summary and its edit? Other summaries will stay.";
    public const string PROPOSED_SummarySelected = "Summary selected.";
    public const string PROPOSED_SummaryEdited = "Edited summary saved. The original is still available.";
    public const string PROPOSED_SummaryDeleted = "Summary deleted.";
    public const string PROPOSED_SummaryAttribution = "Summary type: {0}. Model: {1}. Generated: {2:g}.";
    public const string PROPOSED_EditedAttribution = "Edited by you: {0:g}.";
    public const string PROPOSED_MeetingRecording = "Meeting: recording";
    public const string PROPOSED_MeetingPaused = "Meeting: paused";
    public const string PROPOSED_DictationBusy = "Finish dictation before starting a meeting.";
    public const string PROPOSED_HeadphonesTip = "Tip: wear headphones so the other people's voices are not picked up twice by your microphone.";
    public const string ApprovedScriptVersion = "APPROVED-2026-11-05-0913-AEDT-v1";
    public const string PROPOSED_UnconfiguredProvider = "the summary service (configure its host in Settings > Clean-up)";
    public const string PROPOSED_SummaryHost = "Summary service host: {0}";
    // simplification: retire when audio is saved in encrypted chunks during recording
    // APPROVED 05/11/2026 09:13 AEDT (owner; not reviewed by a lawyer): do not reword.
    public const string PROPOSED_AudioRecovered = "Recording ended unexpectedly. Saved audio and transcript are available.";
    // Retired by chunked saving; kept unchanged for the approved-copy record.
    public const string APPROVED_AudioUntilStop = "Audio is held in memory until you press Stop. If Dictum stops unexpectedly or the computer shuts down before then, the audio may be lost. Only transcript text already saved will remain.";
    public const string PROPOSED_AudioSaveFailed = "The recording could not be saved. Your audio is still in memory. Retry saving or discard it.";
    public const string PROPOSED_Retry = "Retry";
    public const string PROPOSED_TranscriptionFailed = "Transcription stopped unexpectedly. Capture has stopped. Save your audio and stop the meeting.";
    public const string PROPOSED_SaveAudioStop = "Save audio and Stop";
    public const string PROPOSED_Meetings = "Meetings";
    // APPROVED 05/11/2026 09:13 AEDT (owner; not reviewed by a lawyer): do not reword.
    public const string APPROVED_Start = "I confirm that I explained this and everyone agreed. Start recording";
    // APPROVED 05/11/2026 09:13 AEDT (owner; not reviewed by a lawyer): do not reword.
    public const string APPROVED_Import = "I confirm that everyone agreed. Import";
    public const string PROPOSED_Search = "Search meetings";
    public const string PROPOSED_Empty = "No meetings found.";
    public const string PROPOSED_Open = "Open meeting";
    public const string PROPOSED_ListRow = "{0} · {1:g} · {2:hh\\:mm\\:ss} · {3:N0} bytes";
    // APPROVED 05/11/2026 09:13 AEDT (owner; not reviewed by a lawyer): do not reword.
    public const string APPROVED_Cancel = "Cancel";
    // APPROVED 05/11/2026 09:13 AEDT (owner; not reviewed by a lawyer): do not reword.
    public const string APPROVED_Before = "Before you record";
    // APPROVED 05/11/2026 09:13 AEDT (owner; not reviewed by a lawyer): do not reword.
    public const string APPROVED_BeforeImport = "Before you import";
    // APPROVED 05/11/2026 09:13 AEDT (owner; not reviewed by a lawyer): do not reword.
    public const string APPROVED_Agreement = "Tell everyone what you plan to record and how you will use it. Explain the four points below. Ask each person if they agree. Do not record unless everyone clearly agrees.";
    // APPROVED 05/11/2026 09:13 AEDT (owner; not reviewed by a lawyer): do not reword.
    public const string APPROVED_ImportAgreement = "Only import this recording if everyone recorded agreed to the recording and the uses shown here.\n\nCheck the speech service, summary service, access and deletion settings below. Explain any cloud processing or overseas staff access before asking for agreement.\n\nNothing is imported until you press the button. Dictum saves your confirmation and its time. This is your note, not proof that anyone agreed. The original file is not changed.";
    // APPROVED 05/11/2026 09:13 AEDT (owner; not reviewed by a lawyer): do not reword.
    public const string APPROVED_Local = "The summary is written on this computer.";
    // APPROVED 05/11/2026 09:13 AEDT (owner; not reviewed by a lawyer): do not reword.
    public const string APPROVED_LocalSpeech = "The transcript is written on this computer.";
    // APPROVED 05/11/2026 09:13 AEDT (owner; not reviewed by a lawyer): do not reword.
    public const string APPROVED_Ollama = "Ollama makes the summary. A local model works on this computer. A cloud model sends transcript text to Ollama’s cloud service. That service may process or store it overseas. Its terms and your account settings affect access, use and retention. Explain this to everyone before asking them to agree.";
    // APPROVED 05/11/2026 09:13 AEDT (owner; not reviewed by a lawyer): do not reword.
    public const string APPROVED_OwnKey = "Cloud summary is on. Dictum sends transcript text to {0} to make the summary. The service may process or store it overseas. Its terms and your account settings affect access, use and retention. Explain this to everyone before asking them to agree.";
    // APPROVED 05/11/2026 09:13 AEDT (owner; not reviewed by a lawyer): do not reword.
    public const string APPROVED_CloudSpeech = "Cloud speech is on. Dictum sends recorded sound to {0} to make the transcript. The service may process or store it overseas. Its terms and your account settings affect access, use and retention. Explain this to everyone before asking them to agree.";
    // APPROVED 05/11/2026 09:13 AEDT (owner; not reviewed by a lawyer): do not reword.
    public const string APPROVED_KeepForever = "How long Dictum keeps it: there is no automatic deletion. Saved recordings, transcripts and summaries stay until you delete them. Cloud services and copies outside Dictum may have different rules.";
    // APPROVED 05/11/2026 09:13 AEDT (owner; not reviewed by a lawyer): do not reword.
    public const string APPROVED_KeepDays = "How long Dictum keeps it: automatic deletion is set to remove the saved recording after {0} days. The transcript and summary stay until you delete them. This does not delete copies held elsewhere.";
    // APPROVED 05/11/2026 09:13 AEDT (owner; not reviewed by a lawyer): do not reword.
    public const string APPROVED_How = "How did everyone agree?";
    // APPROVED 05/11/2026 09:13 AEDT (owner; not reviewed by a lawyer): do not reword.
    public const string APPROVED_Spoken = "Each person said yes";
    // APPROVED 05/11/2026 09:13 AEDT (owner; not reviewed by a lawyer): do not reword.
    public const string APPROVED_Written = "Each person agreed in writing";
    public const string PROPOSED_Platform = "The meeting app announced the recording";
    public const string PROPOSED_Start = "Start a meeting";
    public const string PROPOSED_Import = "Import a recording";
    // APPROVED 05/11/2026 09:13 AEDT (owner; not reviewed by a lawyer): do not reword.
    public const string APPROVED_Joined = "Someone has joined. Stop recording before asking them to agree. Explain what is recorded, how it is used, who can access it and how long it is kept. Start recording again only after they clearly agree. Your answer and its time are saved as your note, not proof of their agreement.";
    // APPROVED 05/11/2026 09:13 AEDT (owner; not reviewed by a lawyer): do not reword.
    public const string APPROVED_Continue = "I asked and they agreed. Resume recording";
    // APPROVED 05/11/2026 09:13 AEDT (owner; not reviewed by a lawyer): do not reword.
    public const string APPROVED_Refused = "Someone said no";
    public const string PROPOSED_Notes = "Take notes instead";
    public const string PROPOSED_NotesText = "Nothing is being recorded. You can write notes for this meeting instead.";
    public const string PROPOSED_SaveNotes = "Save notes";
    public const string PROPOSED_Marker = "{0:hh\\:mm\\:ss} · {1}";
    // APPROVED 05/11/2026 09:13 AEDT (owner; not reviewed by a lawyer): do not reword.
    public const string APPROVED_MicOnly = "Only sound picked up by your microphone is recorded. Sound playing on this computer is not recorded directly.";
    public const string PROPOSED_Recording = "Recording";
    public const string PROPOSED_Paused = "Paused";
    public const string PROPOSED_Elapsed = "Elapsed time";
    public const string PROPOSED_You = "You (microphone)";
    public const string PROPOSED_Live = "Live transcript";
    public const string PROPOSED_Pause = "Pause";
    public const string PROPOSED_Resume = "Resume";
    public const string PROPOSED_Stop = "Stop";
    public const string PROPOSED_Discard = "Stop and discard";
    public const string PROPOSED_Mark = "Mark this moment";
    public const string PROPOSED_Joined = "Someone joined";
    public const string PROPOSED_Marked = "Moment marked.";
    public const string PROPOSED_Transcript = "Transcript";
    public const string PROPOSED_Summary = "Summary";
    public const string PROPOSED_Template = "Summary template";
    public const string PROPOSED_Regenerate = "Regenerate";
    public const string PROPOSED_NoSummary = "No summary written yet.";
    public const string PROPOSED_Export = "Export Markdown";
    public const string PROPOSED_Copy = "Copy";
    public const string PROPOSED_Delete = "Delete";
    public const string PROPOSED_DeleteQuestion = "Delete the recording, transcript and summary from this computer? This cannot be undone. The original imported file stays where it is.";
    public const string PROPOSED_Busy = "Working…";
    public const string PROPOSED_Error = "That did not work. Check your Meetings settings and that the models are ready, then try again.";
    public const string PROPOSED_ConfigureSummary = "Choose and agree to this summary service under Settings > Clean-up first.";
    public const string PROPOSED_Copied = "Copied.";
    public const string PROPOSED_Saved = "Saved.";
    public const string PROPOSED_Status = "Meeting status";
    // APPROVED 05/11/2026 09:13 AEDT (owner; not reviewed by a lawyer): do not reword.
    public const string APPROVED_Record = "{0}. At {1:g}, you said everyone agreed: {2}. This is your note. It does not prove that anyone agreed.";
    // APPROVED 07/11/2026 (owner, round 1 row 19a): do not reword.
    public const string APPROVED_RecordHeading = "Meeting record";
    // Origin-record lines for confirmations that are not an agreement (1.6 bundle import, 07/11/2026). Only "spoken",
    // "written" and "platform-announced" may use APPROVED_Record; every other saved answer gets its own line, so a refusal
    // is never shown as "Each person said yes". {0} = APPROVED_LiveKind or APPROVED_ImportKind, {1} = the time.
    // APPROVED 07/11/2026 (owner, round 1 rows 19b-19f): do not reword.
    public const string APPROVED_RecordRefused = "{0}. At {1:g}: " + APPROVED_Refused + ".";
    public const string APPROVED_RecordAgreedAgain = "{0}. At {1:g}, you confirmed the notice again.";
    public const string APPROVED_RecordUnconfirmed = "{0}. At {1:g}, someone joined and you did not confirm that they agreed.";
    public const string APPROVED_RecordDiscardRequested = "{0}. At {1:g}, you asked to discard this meeting.";
    public const string APPROVED_RecordUnknown = "{0}. At {1:g}, a record this version of Dictum does not recognise.";
    // APPROVED 05/11/2026 09:13 AEDT (owner; not reviewed by a lawyer): do not reword.
    public const string APPROVED_LiveKind = "Live recording";
    // APPROVED 05/11/2026 09:13 AEDT (owner; not reviewed by a lawyer): do not reword.
    public const string APPROVED_ImportKind = "Import";
    public const string PROPOSED_Segment = "{0:hh\\:mm\\:ss} · {1}: {2}";
    public const string PROPOSED_YouChannel = "You";
    public const string PROPOSED_OthersChannel = "Others";
    public const string PROPOSED_MixedChannel = "Mixed";
    // APPROVED 05/11/2026 09:13 AEDT (owner; not reviewed by a lawyer): do not reword.
    public const string APPROVED_Enable = "Meetings saves recordings you start or import, along with transcripts and summaries. Dictum encrypts saved meeting content. Keep a safe export before moving to another computer. Check your audio-saving and deletion settings.";
    public const string PROPOSED_Enable = "Turn on Meetings";
    // APPROVED 05/11/2026 09:13 AEDT (owner; not reviewed by a lawyer): do not reword.
    public const string APPROVED_Protection = "It does not protect against harmful software running while you\nare signed in.";
    public const string PROPOSED_Folder = "Meetings folder";
    public const string PROPOSED_FolderNote = "Close and reopen Meetings to use a changed folder. Existing meetings stay where they were saved.";
    public const string PROPOSED_Change = "Change";
    // APPROVED by the owner 25/12/2026 14:21 AEDT: do not reword. What "Remove Dictum completely" says about meetings.
    public const string APPROVED_RemovalBusy = "Dictum is working on a meeting. Stop the recording or wait for it to finish, then choose Remove Dictum completely again.";
    public const string APPROVED_RemovalKey = "Dictum's key for your meetings is deleted too. Any of your meetings that are not deleted here, in any folder, can never be opened again.";
    public const string APPROVED_RemovalKeyUnreadable = "Dictum cannot read its key for your meetings just now, so it cannot tell which meetings are yours, and nothing was deleted. Try again in a moment.";
    public const string APPROVED_RemovalSettingsUnreadable = "Dictum cannot read settings.json, so it cannot tell where your meetings are saved, and nothing was deleted. Correct that file, then try again. If you delete it instead, Dictum will not know about a meetings folder you chose. Removing Dictum then leaves those meetings there, and they can never be opened again.";
    public const string APPROVED_RemovalChanged = "Your meetings or summary types changed, or their folder was disconnected, while you were deciding, so nothing was deleted. Choose Remove Dictum completely again to see the new list.";
    public static string APPROVED_RemovalIncludes(int count, string folder, string size) => $"This deletes {Meetings(count)} in {folder} ({size}), with their audio, video, transcripts and summaries.";
    public static string APPROVED_RemovalLeaves(int count, string folder) =>
        $"{(count == 1 ? "1 other item" : $"{count} other items")} in {folder} will be left there: Dictum cannot confirm {(count == 1 ? "it is your meeting" : "they are your meetings")}.";
    public static string APPROVED_RemovalUnreadable(int count, string folder) =>
        $"{(count == 1 ? "1 meeting" : $"{count} meetings")} in {folder} cannot be read just now, so {(count == 1 ? "it" : "they")} will be left there. If {(count == 1 ? "it is" : "they are")} yours, choose Cancel, make sure that folder has finished syncing, then try again.";
    public static string APPROVED_RemovalUnreachable(string folder) => $"The meetings folder {folder} cannot be opened now, so nothing in it is deleted. To delete the meetings in it too, choose Cancel and connect that folder first.";
    public static string APPROVED_RemovalEntries(string store) => $"the meetings entries stored in {store}";
    private static string Meetings(int count) => count == 1 ? "1 saved meeting" : $"{count} saved meetings";
    public const string PROPOSED_Retention = "Keep audio";
    public const string PROPOSED_Forever = "Until I delete it";
    public const string PROPOSED_Days30 = "30 days";
    public const string PROPOSED_Days90 = "90 days";
    public const string PROPOSED_Engine = "Summary engine";
    // APPROVED 05/11/2026 09:13 AEDT (owner; not reviewed by a lawyer): do not reword.
    public const string APPROVED_LocalEngine = "On this computer (default)";
    // APPROVED 05/11/2026 09:13 AEDT (owner; not reviewed by a lawyer): do not reword.
    public const string APPROVED_OllamaEngine = "Ollama — local or cloud model";
    // APPROVED 05/11/2026 09:13 AEDT (owner; not reviewed by a lawyer): do not reword.
    public const string APPROVED_OwnKeyEngine = "My own Claude or OpenAI key (transcript text leaves this PC)";
    // APPROVED 05/11/2026 09:13 AEDT (owner; not reviewed by a lawyer): do not reword.
    public const string APPROVED_DriveWarning = "Dictum has not confirmed that this drive has whole-drive encryption. Dictum encrypts saved meeting content, but other files may be readable if someone takes the drive. Check the drive’s encryption settings in Windows.";
    // The approved warning's last sentence, the only words in it that name the platform. A platform with its own sentence
    // (PlatformWords.DriveEncryptionCheck; the Mac's was APPROVED by the owner 10/12/2026 00:22 AEDT) shows the approved warning with that sentence in its place;
    // Windows shows the approved warning itself, byte for byte.
    internal const string DriveWarningWindowsCheck = "Check the drive’s encryption settings in Windows.";
    public static string DriveWarning(Dictum.Platform.PlatformWords words) => words.DriveEncryptionCheck is { } check
        ? APPROVED_DriveWarning[..^DriveWarningWindowsCheck.Length] + check
        : APPROVED_DriveWarning;
    // APPROVED 05/11/2026 09:13 AEDT (owner; not reviewed by a lawyer): do not reword.
    public const string APPROVED_Dismiss = "Dismiss on this computer";
    public const string PROPOSED_Existing = "Open existing meetings";
    public const string PROPOSED_CloseRecording = "Stop the recording before closing this window.";
    // APPROVED 05/11/2026 09:13 AEDT (owner; not reviewed by a lawyer): do not reword.
    public const string APPROVED_Acknowledged = "At {0:g}, you said you explained this and everyone agreed. This is your note, not proof of their agreement.";
    public const string PROPOSED_General = "General meeting";
    public const string PROPOSED_Client = "Client meeting file note";
    public const string PROPOSED_Lender = "Lender or supplier call";
    public const string PROPOSED_Standup = "Stand-up";
    public static readonly string[] PROPOSED_TemplateNames = [PROPOSED_General, PROPOSED_Client, PROPOSED_Lender, PROPOSED_Standup];
    public static readonly string[] TemplateIds = ["general", "client-file-note", "lender-call", "stand-up"];
    // APPROVED 05/11/2026 09:13 AEDT (owner; not reviewed by a lawyer): do not reword.
    public const string APPROVED_CaptureMicrophone = "What is recorded: sound picked up by this computer’s microphone. This may include nearby voices and sounds.";
    // APPROVED 05/11/2026 09:13 AEDT (owner; not reviewed by a lawyer): do not reword.
    public const string APPROVED_CaptureSystem = "What is recorded: sound picked up by this computer’s microphone and sound playing on this computer.";
    // APPROVED 05/11/2026 09:13 AEDT (owner; not reviewed by a lawyer): do not reword.
    public const string APPROVED_Uses = "What happens to it: Dictum uses the sound to make a transcript, which is a written copy of the speech. It also makes a summary. Both can contain mistakes.";
    // APPROVED 05/11/2026 09:13 AEDT (owner; not reviewed by a lawyer): do not reword.
    public const string APPROVED_Access = "Who can access it: people who can use your signed-in computer may be able to open your meetings. Cloud services receive the sound or text described below. If you share, export or copy meeting content, other people may receive it. Staff who can access it may be overseas.";
    // APPROVED 05/11/2026 09:13 AEDT (owner; not reviewed by a lawyer): do not reword.
    public const string APPROVED_AudioOff = "Dictum does not keep an audio recording after processing. The transcript and summary stay until you delete them. Cloud services and copies outside Dictum may have different rules.";
    // APPROVED 05/11/2026 09:13 AEDT (owner; not reviewed by a lawyer): do not reword.
    public const string APPROVED_AgreementOptions = "Each person said yes\nEach person agreed in writing";
    // APPROVED 05/11/2026 09:13 AEDT (owner; not reviewed by a lawyer): do not reword.
    public const string APPROVED_ConfirmationNote = "Pressing the button saves the time and your answer. This records what you say you explained and how you say everyone agreed. It does not prove that anyone agreed.";
    // APPROVED 05/11/2026 09:13 AEDT (owner; not reviewed by a lawyer): do not reword.
    public const string APPROVED_KindLabels = "Live recording\nImport";
    // APPROVED 05/11/2026 09:13 AEDT (owner; not reviewed by a lawyer): do not reword.
    public const string APPROVED_RefusalNotes = "Recording has stopped. You can type notes instead. Choose Stop and discard to delete this meeting’s saved files.";
    // APPROVED 05/11/2026 09:13 AEDT (owner; not reviewed by a lawyer): do not reword.
    public const string APPROVED_EnableImportsTitle = "Before you turn on imports";
    // APPROVED 05/11/2026 09:13 AEDT (owner; not reviewed by a lawyer): do not reword.
    public const string APPROVED_EnableImportsBody = "Imports are off until you turn them on.\n\nAn imported recording was made outside Dictum. Dictum cannot check whether everyone agreed to the recording or its use here.\n\nCheck that you are allowed to keep, use and share it before you import. Everyone recorded must have agreed to the recording and the uses you explain.\n\nDictum saves a copy. It uses the recording to make a transcript and summary. Your speech and summary settings decide whether sound or text goes to a cloud service. Those services may process or store it overseas.\n\nCheck who can access the meeting and how long Dictum will keep it. Staff who can access it may be overseas.\n\nDictum encrypts the saved meeting copy. The original file stays where it is and is not changed.\n\nFor each import, Dictum saves your confirmation and its time. This is your note, not proof that anyone agreed.\n\nThis notice does not tell you whether an import is lawful.";
    // APPROVED 05/11/2026 09:13 AEDT (owner; not reviewed by a lawyer): do not reword.
    public const string APPROVED_EnableImports = "I understand. Turn on imports";
    // APPROVED 05/11/2026 09:13 AEDT (owner; not reviewed by a lawyer): do not reword.
    public const string APPROVED_ShareReminder = "You are about to copy, export or share meeting content.\n\nPeople who receive it may save it or pass it on. Copies outside Dictum may not have Dictum’s protection. Staff who can access shared content may be overseas.\n\nCheck that you are allowed to share it. Ask everyone recorded to agree to what you will share and who will receive it. Share only what those people need.\n\nAgreement to recording does not automatically include agreement to sharing. This reminder does not tell you whether sharing is lawful.";
    // APPROVED 05/11/2026 09:13 AEDT (owner; not reviewed by a lawyer): do not reword.
    public const string APPROVED_ShareContinue = "I understand. Continue";
    // APPROVED 05/11/2026 09:13 AEDT (owner; not reviewed by a lawyer): do not reword.
    public const string APPROVED_TeamSharing = "Team sharing is off until you turn it on. People with access to the team folder may be able to open what you share. Staff with access may be overseas. Dictum records each share and its time. This does not prove that anyone agreed.";
    // APPROVED 05/11/2026 09:13 AEDT (owner; not reviewed by a lawyer): do not reword.
    public const string APPROVED_Disclaimer = "Meetings does not tell you whether recording or sharing is lawful.\n\nRules can differ between places. Check the rules that apply to you and the other people involved.\n\nDictum requires everyone’s clear agreement before recording or importing. This does not guarantee that recording, importing or sharing is lawful. Your button press records your statement. It does not prove that anyone else agreed.\n\nDictum is free, open-source software. Read its licence for its terms.\n\nThis is not legal advice.";
    // APPROVED 05/11/2026 09:13 AEDT (owner; not reviewed by a lawyer): do not reword.
    public const string APPROVED_EnableConfirm = "I understand. Turn on Meetings";
    // APPROVED 05/11/2026 09:13 AEDT (owner; not reviewed by a lawyer): do not reword.
    public const string APPROVED_EngineNote = "On this computer: Dictum makes the summary here. It does not send the transcript to a cloud summary service.\n\nOllama: a local model makes the summary on this computer. A cloud model sends transcript text to Ollama’s cloud service. Check which model you selected.\n\nClaude or OpenAI: Dictum sends transcript text to your chosen service to make the summary.\n\nCloud speech is a separate setting. If it is on, Dictum sends recorded sound to your chosen speech service.\n\nCloud services may process or store sound or text overseas. Their terms and your account settings affect access, use and retention. Dictum cannot promise how they protect or delete it.\n\nCopying, exporting and team sharing can also send meeting content elsewhere.";
}
