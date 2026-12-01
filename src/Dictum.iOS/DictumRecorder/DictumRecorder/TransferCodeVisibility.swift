import Foundation

// When the six-word transfer code is shown (02/12/2026, owner: "stick with a for now but b is 100% what we need long
// term"). The code is only needed to open a sealed file on a computer. A meeting kept on this device opens with Face ID
// or the passcode, and Send to computer on its page makes a fresh code when the file is moved, so the sealed screen
// shows no code for it. A meeting that is not kept (keeping switched off, or keeping failed) can only ever be opened
// with the code shown at seal, so that one is still shown.
// simplification: a code is still typed on the computer for every meeting moved. Retire this when the phone and the
// computer pair once (option B: a QR code scanned once, then no codes), which needs the desktop app and the §14.A file
// contract to change as well.
enum TransferCodeVisibility {
    /// True when the sealed screen must show the code: the meeting is not kept on this device.
    static func showOnSeal(keepChosen: Bool, keepFailed: Bool) -> Bool {
        !keepChosen || keepFailed
    }

    /// True when a home-screen row may send the sealed file directly. A kept meeting's code was never shown, so its
    /// file is sent from the meeting page (Send to computer), which shows a fresh code alongside it.
    static func rowCanSendFile(saved: Bool) -> Bool {
        !saved
    }
}

#if DEBUG
/// Self-check for the rules above; run from the scratch self-check driver. Returns failures, empty when all pass.
enum TransferCodeVisibilitySelfCheck {
    static func run() -> [String] {
        var failures: [String] = []
        func expect(_ ok: Bool, _ what: String) { if !ok { failures.append(what) } }
        expect(!TransferCodeVisibility.showOnSeal(keepChosen: true, keepFailed: false), "kept meeting hides the code")
        expect(TransferCodeVisibility.showOnSeal(keepChosen: true, keepFailed: true), "keep failed shows the code")
        expect(TransferCodeVisibility.showOnSeal(keepChosen: false, keepFailed: false), "keep off shows the code")
        expect(TransferCodeVisibility.showOnSeal(keepChosen: false, keepFailed: true), "keep off and failed shows the code")
        expect(!TransferCodeVisibility.rowCanSendFile(saved: true), "kept meeting row does not send the file")
        expect(TransferCodeVisibility.rowCanSendFile(saved: false), "code-needed row can send the file")
        return failures
    }
}
#endif
