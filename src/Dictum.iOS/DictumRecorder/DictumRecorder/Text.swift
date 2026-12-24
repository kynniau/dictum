// Every user-facing string in Dictum Recorder lives in this file.
//
// APPROVED_ constants are copied character for character from the approved desktop copy in
// src/Dictum.UI/Views/Meetings/MeetingsText.cs (marked there "APPROVED 05/11/2026 09:13 AEDT (owner; not reviewed
// by a lawyer): do not reword"). Never reword them here; change them only by copying a newer approved desktop text.
//
// PROPOSED_ constants are new for the phone and are proposals awaiting approval.
//
// The phone's consent and notice lines (screen 1 points, bringing in a recording, agreeing the actions, the email
// footers, the permission prompts and the earlier-notice message) are APPROVED 09/12/2026 21:07 AEDT (owner, line by
// line on the consent approval sheet; not reviewed by a lawyer): do not reword. They are phone text, not copies of the
// desktop's. The arrays and scripts built from them keep their PROPOSED_ names but contain approved text only.
//
// Renamed 24/12/2026 16:17 AEDT (owner approved the names and each reworded line): "Dictum Recorder" became "Kynni Recorder"
// in every line, nothing else in those sentences changed, and the two lines that named the computer app say
// "the computer app". FamilyNameSelfCheck at the end of this file pins it.
// The three "all aspects" lines (point 3 keep off and keep on, and the instruction for a recording brought in) are
// APPROVED 09/12/2026 (owner: "Approve all three"; not reviewed by a lawyer): do not reword.
// The 15 release lines that replace the beta, proof-of-concept and experimental wording are APPROVED 09/12/2026 23:04 AEDT
// (owner: "approve all 15 release lines"; not reviewed by a lawyer): do not reword.

import Foundation

// MARK: - Screen 1: Before you record (consent)

let APPROVED_Before = "Before you record"
let APPROVED_Agreement = "Tell everyone what you plan to record and how you will use it. Explain the four points below. Ask each person if they agree. Do not record unless everyone clearly agrees."

let APPROVED_PointRecord = "This device records the sound in the room and encrypts it as it records. No sound is stored in the clear."
let APPROVED_PointTransfer = "The encrypted file is moved to your computer by you. Nothing is sent anywhere by this app."
let APPROVED_PointProcessing = "Transcripts and summaries are made on the computer that imports the file, under its own notice."
let APPROVED_PointKeep = "The encrypted file stays on this device until you delete it. Cloud copies you make have their own rules."

/// The four phone points, in the order shown on screen 1.
/// Point 3 for keep-off, telling people about everything the device does (owner, 09/12/2026: "add the instructions
/// for all aspects of the app"). It replaces APPROVED_PointProcessing on screen 1, which said only that the computer
/// makes the transcript; that approved line is still the point shown for a recording brought in with keep off.
let APPROVED_PointProcessingAll = "The computer that imports the file makes the transcript and summary, under its own notice. If the on-device transcript is switched on, this device also shows the words, who spoke (worked out by comparing voices), and a draft summary and actions while you review. None of it is saved."
let PROPOSED_Points = [APPROVED_PointRecord, APPROVED_PointTransfer, APPROVED_PointProcessingAll, APPROVED_PointKeep]

let APPROVED_How = "How did everyone agree?"
let APPROVED_Spoken = "Each person said yes"
let APPROVED_Written = "Each person agreed in writing"
let APPROVED_AgreementOptions = "Each person said yes\nEach person agreed in writing"

let PROPOSED_TitleLabel = "Meeting title (optional)"
/// Stored as the meeting title when the title field is left empty.
let PROPOSED_DefaultTitle = "Meeting"

let APPROVED_Start = "I confirm that I explained this and everyone agreed. Start recording"

/// The microphone permission prompt. iOS reads it from Info.plist (NSMicrophoneUsageDescription), where it is copied
/// by hand; FamilyNameSelfCheck compares the two.
let PROPOSED_MicUsage = "Kynni Recorder uses the microphone to record a meeting you start. The sound is encrypted as it is recorded."
let PROPOSED_MicDenied = "Kynni Recorder needs the microphone to record. Allow it in Settings."
let PROPOSED_OpenSettings = "Open Settings"

/// The exact text shown on screen 1, saved in the bundle's confirmation as the script that was shown.
let PROPOSED_ConsentScript = APPROVED_Agreement + "\n\n" + PROPOSED_Points.joined(separator: "\n")
let PROPOSED_ScriptVersion = "APPROVED-ios-2026-12-09-v5"

// With "Keep meetings on this device" on (17/11/2026), points 3 and 4 say what is kept, and the script version changes.
// The points and version above stay for keep-off.
let APPROVED_PointProcessingKept = "Transcripts and summaries can be made on this device and are kept on it, encrypted, until you delete them. A computer that imports the file works under its own notice."
let APPROVED_PointKeepKept = "The recording and its notes stay on this device, encrypted and opened with Face ID or the passcode, until you delete them. Cloud copies you make have their own rules."
/// Point 3 for keep-on, naming each thing made on the device (owner, 09/12/2026, as above). Replaces
/// APPROVED_PointProcessingKept wherever it was shown.
let APPROVED_PointProcessingKeptAll = "This device can make a transcript, work out who spoke by comparing voices, and draft a summary and actions. They are kept on it, encrypted, until you delete them. You choose whether to email the summary and actions to anyone. A computer that imports the file works under its own notice."
let PROPOSED_PointsKept = [APPROVED_PointRecord, APPROVED_PointTransfer, APPROVED_PointProcessingKeptAll, APPROVED_PointKeepKept]
let PROPOSED_ConsentScriptKept = APPROVED_Agreement + "\n\n" + PROPOSED_PointsKept.joined(separator: "\n")
let PROPOSED_ScriptVersionKept = "APPROVED-ios-2026-12-09-v6"
/// Earlier keep-on notices: the approved one of 09/12/2026 and the one before it, which said "This phone records".
/// Both told the room that transcripts and summaries are made and kept on the device, so their meetings stay covered.
let PROPOSED_ScriptVersionsKeptEarlier: Set<String> = ["APPROVED-ios-2026-12-09-v4", "PROPOSED-ios-2026-11-17-v2"]

/// The points shown, and the script and version recorded, for the keep setting in force when Start is tapped.
func PROPOSED_PointsFor(keep: Bool) -> [String] { keep ? PROPOSED_PointsKept : PROPOSED_Points }
func PROPOSED_ConsentScriptFor(keep: Bool) -> String { keep ? PROPOSED_ConsentScriptKept : PROPOSED_ConsentScript }
func PROPOSED_ScriptVersionFor(keep: Bool) -> String { keep ? PROPOSED_ScriptVersionKept : PROPOSED_ScriptVersion }

// MARK: - Screen 2: Recording

let PROPOSED_RecordingIndicator = "Recording"
let PROPOSED_ElapsedLabel = "Elapsed time"
let PROPOSED_InputLevel = "Input level"
/// "{0} percent" for VoiceOver on the input level bar.
let PROPOSED_InputLevelValue = "%d percent"
let PROPOSED_NoSoundDetected = "No sound is reaching the microphone. Check the device is not being controlled from another device and that the microphone is allowed."
let PROPOSED_Stop = "Stop and seal"
let PROPOSED_Sealing = "Sealing…"
/// Shown only when the system ended an interruption (for example a phone call) without allowing capture to resume.
let PROPOSED_Interrupted = "Paused: another app or a call stopped the microphone. Nothing is being captured."
let PROPOSED_Resume = "Resume recording"

// MARK: - Screen 3: Sealed

let PROPOSED_SealedHeading = "Sealed"
let PROPOSED_FileLabel = "File"
let PROPOSED_SizeLabel = "Size"
let PROPOSED_CodeLabel = "Transfer code"
let PROPOSED_CodeHint = "Read these six words into the computer app when you import the file. They are not saved anywhere. Write them down now if you need them later."
let PROPOSED_SealedKeptHeading = "Kept on this device"
let PROPOSED_SealedKeptNote = "This meeting is saved on this device, encrypted, and opens with Face ID or your passcode. To move it to your computer, open it from Meetings and tap Send to computer. You will get six words to type in there."
let PROPOSED_Share = "Send the file"
let PROPOSED_Done = "Done"
let PROPOSED_FilesHint = "The file is also in Files → On My iPhone → Kynni Recorder."
let PROPOSED_FilesHintPad = "The file is also in Files → On My iPad → Kynni Recorder."
let PROPOSED_IncompleteNote = "Cut short: the computer app will show this when it is imported."

// MARK: - Screen 4: Recovered

let PROPOSED_RecoverHeading = "A recording was cut short"
let PROPOSED_RecoverBody = "The app closed before the recording was sealed. The part that was captured is encrypted and can still be sealed and imported."
let PROPOSED_RecoverSeal = "Seal what was captured"
let PROPOSED_RecoverNothing = "Nothing was captured before the app closed, so there is nothing to seal."
let PROPOSED_RecoverNoKey = "This recording cannot be sealed because its key is no longer on this device."

// MARK: - Errors

let PROPOSED_FailedHeading = "Something went wrong"
let PROPOSED_StartFailed = "Recording could not start. Nothing was captured."
let PROPOSED_SealFailed = "The recording could not be sealed. The encrypted part stays on this device and will be offered for sealing next time the app opens."
let PROPOSED_CaptureFailed = "Capture stopped early because the encrypted file could not be written. What was captured before then has been sealed."
let PROPOSED_NoMicrophone = "No microphone is available on this device."
let PROPOSED_BackToStart = "Back to start"

// MARK: - Experimental on-device transcript (switch on screen 1, default off)

let APPROVED_OnDeviceTranscriptToggle = "Transcribe on this device"
let APPROVED_OnDeviceTranscriptNote = "The words appear on this device only while you record and until you tap Done. They are not saved and are not sent anywhere. The computer that imports the file makes its own transcript."
let APPROVED_OnDeviceTranscriptNoteKept = "The words are made on this device and kept with the meeting on it, encrypted, until you delete the meeting. They are not sent anywhere. The computer that imports the file makes its own transcript."
let PROPOSED_TranscriptChecking = "Checking for the on-device speech model…"
let PROPOSED_TranscriptAssetsNeeded = "The on-device speech model is not on this device yet. Downloading it from Apple is a one-off and needs the internet."
let PROPOSED_TranscriptDownload = "Download the speech model"
let PROPOSED_TranscriptDownloading = "Downloading the speech model…"
let PROPOSED_TranscriptReady = "The on-device speech model is on this device."
let PROPOSED_TranscriptNotInstalled = "The speech model did not finish installing."
/// "{0}" is the system's error description.
let PROPOSED_TranscriptDownloadFailed = "The speech model could not be downloaded: %@"
let APPROVED_StartNeedsModel = "To start, download the speech model or turn off Transcribe on this device."

let PROPOSED_TranscriptPreparing = "Preparing the on-device speech model…"
let APPROVED_TranscriptListening = "On-device transcript"
let PROPOSED_TranscriptUnavailable = "On-device transcript is not available on this device."
/// "{0}" is the system's error description.
let PROPOSED_TranscriptFailed = "On-device transcript stopped: %@"
let PROPOSED_TranscriptRegion = "On-device transcript so far"
let PROPOSED_TranscriptEmpty = "No words yet."

let APPROVED_TranscriptHeading = "On-device transcript (not saved)"
let APPROVED_TranscriptHeadingKept = "On-device transcript (kept on this device, encrypted)"
let PROPOSED_TranscriptFinishing = "Finishing the on-device transcript…"
let PROPOSED_TranscriptNone = "No words were recognised."
let PROPOSED_CopyTranscript = "Copy transcript"
let PROPOSED_TranscriptCopied = "Copied"

let PROPOSED_FactsHeading = "Experiment facts"
let PROPOSED_FactLocale = "Language used"
let PROPOSED_FactAssets = "Speech model"
let PROPOSED_FactAssetsPreinstalled = "Already on this device (no download)"
/// "{0}" is seconds, one decimal place.
let PROPOSED_FactAssetsInstalled = "Installed on request in %.1f seconds (network event to Apple)"
/// "{0}" is the status before: supported, downloading, installed or unsupported.
let PROPOSED_FactAssetsNoRequest = "No installation request was needed (status before: %@)"
let PROPOSED_FactAssetStatusBefore = "Model status before Start"
let PROPOSED_FactStopToFinal = "Stop to last final words"
/// "{0}" is seconds, one decimal place.
let PROPOSED_FactSeconds = "%.1f seconds"
let PROPOSED_FactNoFinalAfterStop = "No final words arrived after Stop"
let PROPOSED_FactThermal = "Thermal state at Stop"
let PROPOSED_FactOffline = "Transcribed with networking off"
/// Shown when no network path was ever available between Start and Stop.
let PROPOSED_FactYes = "Yes"
let PROPOSED_FactNo = "No (a network was available)"

/// Copied by hand into Info.plist as NSSpeechRecognitionUsageDescription (a plist cannot read this constant).
let APPROVED_SpeechUsage = "Kynni Recorder can show an experimental on-device transcript while you record. Speech is processed on this device only."
/// Replaces APPROVED_SpeechUsage for the App Store (no "experimental"; owner, 09/12/2026). Copied by hand into
/// Info.plist as NSSpeechRecognitionUsageDescription.
let APPROVED_SpeechUsageRelease = "Kynni Recorder turns speech into text on this device, while you record and for meetings you keep. Speech is processed on this device only."

// MARK: - Experimental speaker identification (with the on-device transcript switch)

/// Copied from the approved desktop copy in src/Dictum.Core/Meetings/Speakers/MeetingSpeakers.cs (SpeakerText, "APPROVED
/// 08/11/2026 (owner, round 2): do not reword"): "Other {0}", with the placeholder written as %d. "%d" is the speaker
/// number, 1 for the first voice heard.
let APPROVED_Other = "Other %d"

let APPROVED_SpeakersWorking = "Identifying speakers…"
let PROPOSED_SpeakersUnavailable = "Speaker identification needs the speaker model (not in this build)."
let PROPOSED_SpeakersTooLittle = "Too little speech to tell the voices apart."
/// "{0}" is the system's error description.
let PROPOSED_SpeakersFailed = "Speaker identification stopped: %@"
/// "{0} percent" for VoiceOver on the speaker progress bar.
let PROPOSED_SpeakersProgressValue = "%d percent"
let PROPOSED_SpeakerLinesRegion = "On-device transcript by speaker"

let PROPOSED_FactSegments = "Transcript segments"
let PROPOSED_FactSegmentTimes = "Segment times from"
let PROPOSED_FactTimesWords = "Word time ranges"
let PROPOSED_FactTimesResults = "Result time ranges"
let PROPOSED_FactTimesWhole = "No time ranges: one segment for the whole recording"
let PROPOSED_FactWindows = "Voice windows"
/// "{0}" windows cut from the segments, "{1}" of them with a voice print.
let PROPOSED_FactWindowsValue = "%d cut, %d with a voice print"
let PROPOSED_FactEmbedding = "Voice print time"
/// "{0}" is seconds, "{1}" seconds per minute of audio, one decimal place each.
let PROPOSED_FactEmbeddingValue = "%.1f seconds (%.1f seconds per minute of audio)"
let PROPOSED_FactClustering = "Clustering time"
let PROPOSED_FactSpeakers = "Speakers found"
let PROPOSED_FactThreshold = "Separation threshold"
/// "{0}" is the cosine-distance threshold, two decimal places.
let PROPOSED_FactThresholdValue = "%.2f"
let PROPOSED_FactWindowRule = "Window rule"
/// "{0}" window seconds, "{1}" seconds between window starts, "{2}" the shortest segment given a window.
let PROPOSED_FactWindowRuleValue = "%.1f s every %.1f s, none under %.1f s"
let PROPOSED_FactLinkage = "Linkage"
let PROPOSED_FactLinkageComplete = "Complete"
let PROPOSED_FactLinkageAverage = "Average (UPGMA)"
let PROPOSED_FactSegmentMean = "One voice print per segment"
let PROPOSED_FactClustered = "Vectors clustered"
let PROPOSED_FactDesktopRule = "Same as the desktop"
let PROPOSED_FactSegmentVectors = "Segment vectors"
let PROPOSED_FactDistanceP50 = "Distance between vectors, median"
let PROPOSED_FactDistanceP90 = "Distance between vectors, 90th percentile"
let PROPOSED_FactDistanceMax = "Distance between vectors, largest"
let PROPOSED_FactSmallestBetween = "Smallest distance between clusters at the cut"
let PROPOSED_FactLargestMerge = "Largest merge applied"
/// "{0}" is a cosine distance, three decimal places.
let PROPOSED_FactDistanceValue = "%.3f"
/// VoiceOver before a line's words: "{0}" is the mm:ss shown before the line.
let PROPOSED_LineAt = "at %@"
let APPROVED_SpeakersExperimentalNote = "Speaker labels are worked out by comparing voices and can be wrong. Check them against who was actually speaking."
let PROPOSED_FactPcm = "Sound kept in memory"
/// "{0}" is megabytes (1,000,000 bytes), one decimal place.
let PROPOSED_FactMegabytes = "%.1f MB"
let PROPOSED_FactCap = "60-minute memory limit reached"
let PROPOSED_FactCapNo = "No"
let PROPOSED_FactNotRun = "Not run"

// MARK: - Brand and home screen (proof of concept)

let PROPOSED_BrandName = "Kynni"
let APPROVED_RecorderTag = "Recorder"
let APPROVED_ProofOfConcept = "Free and open source. No account, no ads, nothing sent anywhere by this app."
let PROPOSED_NewMeeting = "New meeting"
let PROPOSED_SealedRecordings = "Sealed recordings"
let PROPOSED_NoRecordings = "No sealed recordings yet. Each meeting you record is sealed here until you send or delete it."
let PROPOSED_SettingsButton = "Settings"
let PROPOSED_Back = "Back"
/// VoiceOver for a sealed file row: "{0}" the file name, "{1}" the date, "{2}" the size.
let PROPOSED_RecordingRow = "%@, %@, %@"
let PROPOSED_ShareRecording = "Send this file"
let PROPOSED_DeleteRecording = "Delete this file"
/// Confirmation title: "{0}" is the file name.
let PROPOSED_DeleteConfirmTitle = "Delete %@?"
let PROPOSED_DeleteConfirmMessage = "This deletes the sealed file from this device. It cannot be undone. Copies you have already sent are not affected."
let PROPOSED_DeleteConfirm = "Delete the file"
let PROPOSED_Cancel = "Cancel"
let PROPOSED_DeleteFailed = "The file could not be deleted."

// MARK: - Settings screen

let PROPOSED_SettingsTitle = "Settings"
let PROPOSED_SettingsDone = "Done"
let PROPOSED_SectionEngine = "Transcription engine"
let PROPOSED_EngineApple = "Apple on-device"
let PROPOSED_EngineAppleAvailable = "Available, runs offline"
let PROPOSED_EngineAppleUnavailable = "Not available on this device"
let PROPOSED_Selected = "Selected"
let PROPOSED_SectionSpeakers = "Speaker labels"
let PROPOSED_SpeakerLabelsToggle = "Label speakers after the meeting"
let PROPOSED_ThresholdLabel = "Separation threshold"
let PROPOSED_ThresholdHint = "Higher joins more voices into one speaker; lower splits them apart."
let PROPOSED_SectionMeetingType = "Meeting type"
let PROPOSED_MeetingTypePicker = "Meeting type"
let PROPOSED_SectionSummary = "Summary"
let PROPOSED_SummaryApple = "On this device — Apple model"
let PROPOSED_SummaryAppleNotAvailable = "Not available on this device"
let PROPOSED_SummaryAppleAvailable = "Available, runs on this device"
let PROPOSED_SectionAppearance = "Appearance"
let PROPOSED_AppearanceAutomatic = "Automatic"
let PROPOSED_AppearanceLight = "Light"
let PROPOSED_AppearanceDark = "Dark"
let PROPOSED_SectionKeep = "Keep meetings on this device"
let PROPOSED_KeepToggle = "Keep meetings on this device"
let PROPOSED_KeepNote = "Saved meetings are encrypted on this device and open with Face ID or your passcode. Nothing is sent anywhere."
let PROPOSED_KeepOffNote = "Off: after sealing, the key is deleted and nothing about the meeting is kept on this device except the sealed file."
let PROPOSED_SectionAbout = "About"
let PROPOSED_AboutVersion = "Version"
let PROPOSED_AboutBuild = "Build"
let PROPOSED_BuildShaUnknown = "Not stamped"
let PROPOSED_AboutLicences = "Licences"
let PROPOSED_LicenceDictum = "Kynni Recorder: MIT licence, Kynni Pty Ltd"
let PROPOSED_LicenceSherpa = "sherpa-onnx: Apache License 2.0"
let PROPOSED_LicenceOnnx = "ONNX Runtime: MIT licence, Microsoft"
let PROPOSED_LicenceCampPlus = "3D-Speaker CAM++ speaker model: Apache License 2.0"
let PROPOSED_LicenceBip39 = "BIP-39 English word list (transfer code): MIT licence"

// Meeting type names. The same words as the desktop's built-in summary types (SummaryTemplates.Builtins in
// src/Dictum.Core/Meetings/Summary/SummaryTemplate.cs), which are not marked approved copy there, so PROPOSED_ here.
let PROPOSED_TypeGeneral = "General meeting"
let PROPOSED_TypeClientFileNote = "Client file note"
let PROPOSED_TypeLenderCall = "Lender call"
let PROPOSED_TypeStandUp = "Stand-up"

// MARK: - Speaker naming (copied from src/Dictum.Core/Meetings/Speakers/MeetingSpeakers.cs, SpeakerText, "APPROVED
// 08/11/2026 (owner, round 2): do not reword"; "{0}" written as %@ or %d)

let APPROVED_FewerSpeakers = "Fewer speakers"
let APPROVED_MoreSpeakers = "More speakers"
let APPROVED_RenameSpeaker = "Name for %@"
let APPROVED_SaveNames = "Save names"
let APPROVED_Limits = "Two similar voices on one line may be merged. Names apply to this meeting only."
let APPROVED_Separating = "Identifying speakers…"
let APPROVED_Separated = "Speakers identified: %d."
let APPROVED_InvalidName = "Use letters, numbers, spaces, full stops, hyphens and apostrophes in a name."

// MARK: - Review (end of meeting)

let PROPOSED_ReviewHeading = "Before everyone leaves"
let PROPOSED_ReviewIntro = "Check the transcript, name the speakers, agree the actions, then continue to the sealed file. Nothing on this screen is saved."
let PROPOSED_ReviewTranscript = "Transcript"
let PROPOSED_RenameHint = "Tap a speaker to give them a name for this meeting."
/// VoiceOver hint on a speaker chip.
let PROPOSED_RenameAction = "Name this speaker"
let PROPOSED_NameField = "Name"
let PROPOSED_ReviewSummary = "Summary"
let PROPOSED_MakeSummary = "Write the summary on this device"
let PROPOSED_MakeSummaryAgain = "Write the summary again"
let PROPOSED_SummaryWorking = "Writing the summary on this device…"
let PROPOSED_SummaryDone = "Summary written on this device"
let PROPOSED_SummaryUnavailable = "On-device summary is not available on this device."
/// "{0}" is the system's error description.
let PROPOSED_SummaryFailed = "The summary could not be written: %@"
let PROPOSED_SummaryTooLong = "The transcript is too long for the on-device model, even in parts."
let PROPOSED_SummaryNeedsTranscript = "There is no transcript to summarise."
let PROPOSED_SummaryWaitSpeakers = "Waiting for the speaker step to finish…"
let APPROVED_SummaryExperimentalNote = "Drafted on this device and can be wrong. Check every action against what was actually said."
let PROPOSED_SummaryFactsHeading = "Summary facts"
let PROPOSED_FactModelAvailable = "On-device model available"
let PROPOSED_FactModelReason = "Why not available"
let PROPOSED_ReasonDeviceNotEligible = "This device cannot run it"
let PROPOSED_ReasonNotEnabled = "Apple Intelligence is turned off"
let PROPOSED_ReasonNotReady = "The model is not ready (the system may still be downloading it)"
let PROPOSED_ReasonOther = "Other reason reported by the system"
let PROPOSED_FactModelStatusBefore = "Model status before the summary"
let PROPOSED_FactModelRequest = "Download requested by this app"
let PROPOSED_FactModelRequestNo = "No (the system manages the model; this app cannot request it)"
let PROPOSED_FactSummarySeconds = "Seconds to the summary"
let PROPOSED_FactSummaryParts = "Transcript parts summarised"
let PROPOSED_FactModelStatusAvailable = "available"
let PROPOSED_FactModelStatusUnavailable = "unavailable"
let PROPOSED_FactModelStatusNotChecked = "not checked (needs iOS 26 or later)"
let PROPOSED_ReviewActions = "Who does what"
let PROPOSED_ActionOwner = "Who"
let PROPOSED_ActionOwnerPick = "Choose who"
let PROPOSED_ActionText = "Action"
let PROPOSED_ActionByWhen = "By when (optional)"
let PROPOSED_AddAction = "Add an action"
let PROPOSED_RemoveAction = "Remove this action"
let PROPOSED_NoActions = "No actions yet. Add one, or write the summary to suggest some."
/// VoiceOver label for an action row: "{0}" is its number.
let PROPOSED_ActionRow = "Action %d"
let PROPOSED_ReviewAgreement = "Agreement"
let APPROVED_AgreementText = "Read the summary and the actions aloud. Each person confirms their own actions."
let APPROVED_EveryoneConfirmed = "Everyone confirmed"
/// "{0}" is the time, for example 4:05 pm.
let APPROVED_ConfirmedAt = "Everyone confirmed at %@"
let APPROVED_ConfirmedNote = "Recorded on this screen only for this proof of concept; nothing is saved."
/// Replaces APPROVED_ConfirmedNote for the App Store (no "proof of concept"; owner, 09/12/2026).
let APPROVED_ConfirmedNoteRelease = "Shown on this screen only. This meeting is not kept on this device, so the confirmation is not saved."
let APPROVED_ConfirmedNoteKept = "The confirmation time is saved with the meeting on this device, encrypted."
let PROPOSED_ReviewIntroKept = "Check the transcript, name the speakers, agree the actions, then continue to the sealed file. What you do here is saved with the meeting on this device, encrypted, when you tap Done."
let PROPOSED_ContinueToSealed = "Continue to the sealed file"
let PROPOSED_ReviewSealedNote = "The recording is already sealed. This screen only helps you agree the actions before everyone leaves."

// MARK: - Compose email

let PROPOSED_ComposeEmail = "Compose summary email"
let PROPOSED_ComposeTitle = "Summary email"
let PROPOSED_ComposeIntro = "Add who should get it. Your Mail app opens with the email ready; you check it and send it yourself. This app sends nothing."
let PROPOSED_RecipientField = "Email address"
let PROPOSED_AddRecipient = "Add"
/// VoiceOver: "{0}" is the address.
let PROPOSED_RemoveRecipient = "Remove %@"
let PROPOSED_RecipientInvalid = "That does not look like an email address."
let PROPOSED_OpenInMail = "Open in Mail"
let PROPOSED_MailUnavailable = "No mail app could be opened on this device."
/// "{0}" is the meeting date, DD/MM/YYYY.
let PROPOSED_EmailSubject = "Meeting summary and actions — %@"
let PROPOSED_EmailSummaryHeading = "Summary"
let PROPOSED_EmailActionsHeading = "Actions"
let PROPOSED_EmailNoSummary = "No summary was written."
let PROPOSED_EmailNoActions = "No actions were recorded."
let PROPOSED_EmailUnassigned = "Not yet assigned"
/// "{0}" is the by-when text.
let PROPOSED_EmailByWhen = " (by %@)"
let APPROVED_EmailSealedLine = "The recording of this meeting is sealed and held by the organiser."

// MARK: - Meetings kept on this device (17/11/2026)

/// Copied by hand into Info.plist as NSFaceIDUsageDescription (a plist cannot read this constant).
let APPROVED_FaceIDUsage = "Kynni Recorder uses Face ID to open your saved meetings."
/// The reason shown in the Face ID / passcode prompt.
let PROPOSED_FaceIDReason = "Open your saved meetings"
let PROPOSED_Meetings = "Meetings"
let PROPOSED_NoMeetings = "No meetings yet. Each meeting you record is kept here, encrypted, until you delete it."
let PROPOSED_StateSaved = "Saved on this device"
let PROPOSED_StateCodeNeeded = "Sealed — code needed"
/// Row title before the meeting is opened (the title is encrypted): "{0}" is the date and time.
let PROPOSED_MeetingOn = "Meeting on %@"
/// "{0}" is the duration, for example 12:04.
let PROPOSED_DurationAbout = "about %@"
/// VoiceOver for a meeting row: "{0}" title, "{1}" date, "{2}" duration, "{3}" size, "{4}" state.
let PROPOSED_MeetingRow = "%@, %@, %@, %@, %@"
let PROPOSED_OpenMeeting = "Open this meeting"
let PROPOSED_OpenFailed = "The meeting could not be opened."
let PROPOSED_AuthFailed = "Face ID or the passcode was not confirmed, so the meeting stays locked."
let PROPOSED_AuthUnavailable = "This device has no passcode set, so saved meetings cannot be opened. Set a passcode in Settings."
let PROPOSED_KeyMissing = "This meeting's key is no longer on this device. Unlock it with its six words."
let PROPOSED_UnlockWithWords = "Unlock with the six words"
let PROPOSED_UnlockTitle = "Unlock with the six words"
let PROPOSED_UnlockIntro = "Type the six words shown when this meeting was sealed. The meeting is then kept on this device, encrypted, and opens with Face ID or your passcode."
let PROPOSED_UnlockField = "Six words"
let PROPOSED_UnlockButton = "Unlock"
let PROPOSED_Unlocking = "Checking the words…"
let PROPOSED_UnlockWrong = "Those words do not unlock this meeting."
let PROPOSED_UnlockNeedsSix = "Type exactly six words."
let PROPOSED_UnlockFailed = "The meeting could not be unlocked."
let PROPOSED_KeepOffUnlock = "Turn on Keep meetings on this device in Settings to unlock and keep this meeting."
let PROPOSED_KeepFailed = "This meeting could not be kept on this device. The sealed file and its six words are unaffected."

// Meeting detail
let PROPOSED_MeetingBack = "Meetings"
let PROPOSED_DetailTranscript = "Transcript"
let PROPOSED_DetailNoTranscript = "No transcript was made for this meeting."
let PROPOSED_DetailSummaryField = "Summary text"
let PROPOSED_DetailNoSummary = "No summary yet."
let PROPOSED_DetailConfirmed = "Confirmed"
let PROPOSED_DetailNotConfirmed = "Not confirmed on this device"
let PROPOSED_DetailFacts = "Facts"
let PROPOSED_FactEngine = "Transcription engine"
let PROPOSED_FactStarted = "Started"
let PROPOSED_FactDuration = "Duration"
let PROPOSED_FactMeetingType = "Meeting type"
let PROPOSED_Saved = "Saved on this device"
let PROPOSED_SaveFailed = "Changes could not be saved on this device."
let PROPOSED_SendToComputer = "Send to computer"
let PROPOSED_Rewrapping = "Making a new six-word code…"
let PROPOSED_RewrapFailed = "A new code could not be made. The file is unchanged."
let PROPOSED_NewCodeNote = "This is a new code for this file. The code shown earlier no longer opens it."
let PROPOSED_PlayRecording = "Play recording"
let PROPOSED_PauseRecording = "Pause"
let PROPOSED_StopPlayback = "Stop"
let PROPOSED_Decrypting = "Opening the recording in memory…"
let PROPOSED_PlayFailed = "The recording could not be played."
let PROPOSED_NoAudio = "This meeting has no recording to play."
/// "{0}" is minutes.
let PROPOSED_PlayCapNote = "Only the first %d minutes play on this device in this build."
let PROPOSED_PlaybackPosition = "Playback position"
let PROPOSED_DeleteMeeting = "Delete meeting"
let PROPOSED_DeleteMeetingTitle = "Delete this meeting?"
let PROPOSED_DeleteMeetingMessage = "This deletes the sealed file, the transcript, the summary and the key from this device. It cannot be undone. Copies you have already sent are not affected."
let PROPOSED_DeleteMeetingConfirm = "Delete the meeting"
let PROPOSED_TranscribeHere = "Transcribe on this device"
let PROPOSED_Transcribing = "Transcribing on this device…"
let PROPOSED_TranscribeAgain = "Transcribe again"
let PROPOSED_TranscribeAgainTitle = "Transcribe this meeting again?"
let PROPOSED_TranscribeAgainMessage = "The new transcript replaces this one. Speaker names you typed are removed, because the speakers are numbered afresh. The summary and actions stay as they are."
let PROPOSED_TranscribeAgainConfirm = "Replace the transcript"
let APPROVED_TranscribeNeedsModel = "The on-device speech model is not on this device. Turn on Transcribe on this device for a new meeting to download it, then try again."
let PROPOSED_TranscribeUnavailable = "Transcribing on this device needs iOS 26 or later with Apple's on-device speech model."
/// "{0}" is the system's error description.
let PROPOSED_TranscribeFailed = "The transcript could not be made: %@"
let PROPOSED_TranscribeNone = "No words were recognised in the recording."
/// The email footer for a kept meeting.
let APPROVED_EmailKeptLine = "The recording of this meeting is kept by the organiser, encrypted."
let APPROVED_TranscribeEarlierNotice = "This meeting was recorded under the earlier notice, which said transcripts are made on the computer that imports the file, so it is not transcribed on this device."

// Test mode (owner testing only, DEBUG builds; 17/11/2026).
let PROPOSED_SectionTestMode = "Testing"
let PROPOSED_TestModeToggle = "Use one code for every meeting"
let PROPOSED_TestModeNote = "For your own testing only. Every meeting sealed while this is on opens with the same six words, shown below. Turn it off before recording anything that is not a test."
let PROPOSED_TestModeNoCode = "The code could not be saved. Meetings will get a fresh code."

// "Your voice" set-up (Settings) and its facts line (18/11/2026).
let PROPOSED_HostVoiceTitle = "Your voice"
let PROPOSED_HostVoiceRowNote = "Record a short sample once, so your own lines in each meeting's transcript show your name."
let PROPOSED_HostVoiceIntro = "Read the passage below aloud in your normal voice for about 30 seconds. After that, in each meeting, the speaker whose voice matches yours is shown with the name you type here."
let PROPOSED_HostVoicePrivacy = "Kynni Recorder keeps a voice-print, a list of numbers made from your voice, not the recording. The recording is discarded as soon as the voice-print is made. The voice-print stays on this device, is never put in a meeting file, and you can remove it here at any time."
let PROPOSED_HostVoiceNameField = "Name to show for you"
let PROPOSED_HostVoicePassageHeading = "Read this aloud"
let PROPOSED_HostVoicePassage = "On most mornings I make a cup of tea before I open the window and check the weather. If the sky is clear, I walk to the shops to buy bread, milk and a few pieces of fruit. Along the way I pass a small park where children play and dogs chase each other across the grass. Later I sort the post, water the plants on the back step, and write a short list of the jobs I would like to finish before dinner."
let PROPOSED_HostVoiceStart = "Start reading"
let PROPOSED_HostVoiceStop = "Stop and save"
/// "{0}" is the shortest recording in seconds, "{1}" the longest.
let PROPOSED_HostVoiceRecordingHint = "Keep reading. You can stop after %d seconds. Recording stops by itself at %d seconds."
/// "{0}" is whole seconds recorded so far.
let PROPOSED_HostVoiceSeconds = "%d seconds"
let PROPOSED_HostVoiceWorking = "Making your voice-print…"
let PROPOSED_HostVoiceNotEnough = "Not enough speech was heard to make a voice-print. Find a quiet place and try again."
let PROPOSED_HostVoiceUnavailable = "The voice model is not in this build, so a voice-print cannot be made."
let PROPOSED_HostVoiceInterrupted = "Recording was interrupted, so nothing was kept. Try again."
let PROPOSED_HostVoiceSaveFailed = "The voice-print could not be saved on this device. Try again."
/// "{0}" is the name the user typed.
let PROPOSED_HostVoiceSavedAs = "Your voice is set up. The matching speaker in each meeting is shown as \u{201C}%@\u{201D}."
let PROPOSED_HostVoiceAgain = "Do it again"
let PROPOSED_HostVoiceRemove = "Remove my voice"
let PROPOSED_HostVoiceRemoveTitle = "Remove your voice-print?"
let PROPOSED_HostVoiceRemoveMessage = "This deletes the voice-print and the name from this device. Names already given in kept meetings stay as they are."
let PROPOSED_HostVoiceRemoveFailed = "The voice-print could not be removed. Try again."
let PROPOSED_FactHostVoice = "Your voice"
let PROPOSED_FactHostVoiceNone = "Not set up"
let PROPOSED_FactHostVoiceNoGroups = "Set up; no speaker groups to compare"
/// "{0}" is the speaker number, "{1}" the cosine distance.
let PROPOSED_FactHostVoiceMatched = "Set up; matched speaker %d at distance %.3f"
/// "{0}" is the nearest group's cosine distance.
let PROPOSED_FactHostVoiceNoMatch = "Set up; no match (nearest distance %.3f)"

// "Your words": fixes for names and terms the phone keeps getting wrong (Settings and a kept meeting; 18/11/2026).
let PROPOSED_YourWordsTitle = "Your words"
let PROPOSED_YourWordsRowNote = "Fix names and terms the device keeps writing wrongly."
let PROPOSED_YourWordsIntro = "When the device keeps writing a name or a term wrongly, add it here. After each transcription, the words on the left are changed to the words on the right."
let PROPOSED_YourWordsHeardField = "The device writes"
let PROPOSED_YourWordsMeantField = "It should say"
let PROPOSED_YourWordsAdd = "Add"
let PROPOSED_YourWordsListHeading = "Your fixes"
let PROPOSED_YourWordsEmpty = "Nothing added yet."
/// "{0}" is what the phone writes, "{1}" what it should say.
let PROPOSED_YourWordsPair = "\u{201C}%@\u{201D} becomes \u{201C}%@\u{201D}"
/// "{0}" is what the phone writes.
let PROPOSED_YourWordsRemove = "Remove the fix for \u{201C}%@\u{201D}"
let PROPOSED_YourWordsRisk = "A fix is made every time those words appear, even when someone really said them. Short everyday words are best left out."
let PROPOSED_YourWordsPrivacy = "This list stays on this device and is never put in a meeting file. You can remove a fix here at any time. Transcripts already made keep the words they have."
let PROPOSED_YourWordsFull = "The list is full. Remove a fix to add another."
let PROPOSED_YourWordsSaveFailed = "Your words could not be saved on this device. Try again."
let PROPOSED_FixLineHint = "Tap a line to fix words the device got wrong."
let PROPOSED_FixLineAction = "Opens this line so you can fix its words"
let PROPOSED_FixLineTitle = "Fix this line"
let PROPOSED_FixLineField = "What was said"
let PROPOSED_FixLineNote = "Change only the words that are wrong. The recording itself is not changed, and the summary and actions stay as they are."
let PROPOSED_FixLineSave = "Save"
let PROPOSED_FixAlways = "Always fix this"
/// "{0}" is what the phone wrote, "{1}" what it should say.
let PROPOSED_FixAlwaysNote = "Every time the device writes \u{201C}%@\u{201D}, it is changed to \u{201C}%@\u{201D}: in the rest of this meeting and in every transcript made from now on, even when someone really said those words. The fix is kept in Your words in Settings, where you can remove it."
let PROPOSED_FixNotKept = "The line was fixed, but the fix could not be added to Your words."
let PROPOSED_FactYourWords = "Your words fixes made"

#if DEBUG
// Whisper test: test builds only, never in a release (a kept meeting; 18/11/2026).
let PROPOSED_WhisperTrialButton = "Test: transcribe again with Whisper"
let PROPOSED_WhisperTrialTitle = "Transcribe again with Whisper? (test)"
let PROPOSED_WhisperTrialMessage = "This is a test. The meeting is transcribed again on this device with the Whisper model you copied here, and the new transcript replaces this one. Speaker names you typed are removed, because the speakers are numbered afresh. The summary and actions stay as they are. Keep this screen open until it finishes."
let PROPOSED_WhisperTrialConfirm = "Replace the transcript (test)"
let PROPOSED_WhisperTrialLoading = "Whisper test: loading the model…"
/// "{0}" is the piece being transcribed, "{1}" how many pieces there are.
let PROPOSED_WhisperTrialPiece = "Whisper test: piece %d of %d…"
/// "{0}" time taken, "{1}" recording length, "{2}" seconds to load the model, "{3}" peak memory in MB, "{4}" thermal state.
let PROPOSED_WhisperTrialNote = "Whisper test: took %@ for a %@ recording (model load %.1f s). Peak memory %@ MB. Thermal state at the end: %@."
let PROPOSED_WhisperTrialMemoryUnknown = "unknown"
let PROPOSED_WhisperTrialMissing = "Whisper test: the model files are not on this device. Copy turbo-encoder.int8.onnx, turbo-decoder.int8.onnx and turbo-tokens.txt into Library/Application Support/WhisperTrial in the app's container to try it."
let PROPOSED_WhisperTrialNotLoaded = "Whisper test: the model could not be loaded."
let PROPOSED_WhisperTrialNoLibrary = "Whisper test: this build does not include the speech library."
let PROPOSED_WhisperTrialStopped = "Whisper test: stopped. The transcript was not changed."
let PROPOSED_FactTranscribeTime = "Time to transcribe (test)"
let PROPOSED_ThermalNominal = "nominal"
let PROPOSED_ThermalFair = "fair"
let PROPOSED_ThermalSerious = "serious"
let PROPOSED_ThermalCritical = "critical"
let PROPOSED_ThermalUnknown = "unknown"
#endif

// MARK: - Redesign (Chambers), 19/11/2026

/// Home: the caption beside "Bring in a recording", under New meeting.
let PROPOSED_HomeCaption = "Encrypted as it records"
/// Home: the "more" menu at the end of each meeting row (share, delete).
let PROPOSED_RowMoreActions = "More actions"
/// Recording screen: beside the lock, top right. The sound is encrypted as it is recorded.
let PROPOSED_Encrypted = "Encrypted"
/// Meeting page: opens the fields to change, add or remove actions under the read-only list.
let PROPOSED_EditActions = "Edit actions"

// MARK: - Your words: fixes that are offered, not made (27/11/2026)

let PROPOSED_YourWordsAsk = "Ask me first"
let PROPOSED_YourWordsAskNote = "The fix is offered on the line, and made only when you tap it."
let PROPOSED_YourWordsHintsField = "Only in meetings that mention"
let PROPOSED_YourWordsHintsNote = "Optional. Words separated by commas, for example: GST, lodge, lodged. Each is matched as a whole word. Leave it empty to offer the fix in every meeting."
let PROPOSED_YourWordsAsksAlways = "Offered in every meeting"
/// %@ is the hint words, separated by commas.
let PROPOSED_YourWordsAsksWhen = "Offered when the meeting mentions: %@"
/// The button under a transcript line; %@ is what the words would become.
let PROPOSED_SuggestionButton = "%@?"
/// VoiceOver: the first %@ is the words as written, the second what they would become.
let PROPOSED_SuggestionAction = "Change \u{201C}%@\u{201D} to \u{201C}%@\u{201D} on this line"

#if DEBUG
/// The App Store does not take apps that call themselves a beta, a demo or a test (owner, 09/12/2026: step 1 of the
/// release). Every line a release build shows in place of the old beta wording must stay free of those words.
enum ReleaseWordingSelfCheck {
    static let shown = [APPROVED_OnDeviceTranscriptToggle, APPROVED_OnDeviceTranscriptNote, APPROVED_OnDeviceTranscriptNoteKept,
                        APPROVED_StartNeedsModel, APPROVED_TranscriptListening, APPROVED_TranscriptHeading,
                        APPROVED_TranscriptHeadingKept, APPROVED_SpeakersWorking, APPROVED_SpeakersExperimentalNote,
                        APPROVED_RecorderTag, APPROVED_ProofOfConcept, APPROVED_SummaryExperimentalNote,
                        APPROVED_TranscribeNeedsModel, APPROVED_SpeechUsageRelease, APPROVED_ConfirmedNoteRelease]
    static func run() -> [String] {
        let banned = ["beta", "experimental", "proof of concept", "test of the method", "prototype"]
        return shown.map { line in
            let hit = banned.filter { line.lowercased().contains($0) }
            return (hit.isEmpty ? "PASS" : "FAIL") + " release wording: \(line.prefix(50))" + (hit.isEmpty ? "" : " says \(hit)")
        }
    }
}
#endif

#if DEBUG
/// The family was renamed on 24/12/2026 (owner): the phone app is "Kynni Recorder". No line a person reads may carry the
/// old name, and the permission prompts in the built app's Info.plist must match the approved text here (they are
/// copied by hand). `info` is the built app's Info.plist; pass nil to check the lines in this file only.
/// The "Dictum" marker inside the meeting file is not a line a person reads and must never change.
enum FamilyNameSelfCheck {
    static let name = "Kynni Recorder"
    static let old = "dictum"
    static let named = [APPROVED_FaceIDUsage, APPROVED_SpeechUsageRelease, APPROVED_SpeechUsage, PROPOSED_MicUsage, PROPOSED_MicDenied,
                        PROPOSED_FilesHint, PROPOSED_FilesHintPad, PROPOSED_LicenceDictum, PROPOSED_HostVoicePrivacy]
    static let unnamed = [PROPOSED_CodeHint, PROPOSED_IncompleteNote]
    static func run(info: [String: Any]?) -> [String] {
        var out: [String] = []
        func check(_ what: String, _ ok: Bool) { out.append((ok ? "PASS" : "FAIL") + " family name: " + what) }
        check("the header reads \(name)", PROPOSED_BrandName + " " + APPROVED_RecorderTag == name)
        for line in named { check("names the app: \(line.prefix(50))", line.contains(name)) }
        for line in named + unnamed { check("old name gone: \(line.prefix(50))", !line.lowercased().contains(old)) }
        guard let info else {
            out.append("SKIP family name: no Info.plist given, so the icon name and the three prompts were not checked")
            return out
        }
        check("icon name", info["CFBundleDisplayName"] as? String == name)
        check("Face ID prompt is the approved text", info["NSFaceIDUsageDescription"] as? String == APPROVED_FaceIDUsage)
        check("speech prompt is the approved text", info["NSSpeechRecognitionUsageDescription"] as? String == APPROVED_SpeechUsageRelease)
        check("microphone prompt is the approved text", info["NSMicrophoneUsageDescription"] as? String == PROPOSED_MicUsage)
        return out
    }
}
#endif
