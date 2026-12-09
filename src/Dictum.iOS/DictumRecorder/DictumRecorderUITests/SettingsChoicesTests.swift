import XCTest

/// Settings lists only choices the app can offer. A greyed-out choice that no device can ever pick (build 4 had four:
/// three whisper.cpp engines "Not yet measured" and "Own API key", "Not in this build") reads as an unfinished feature,
/// and App Review is for apps that are complete (Guideline 2.1; owner, 10/12/2026: remove them for build 5).
@MainActor
final class SettingsChoicesTests: XCTestCase {
    override func setUp() {
        continueAfterFailure = false
    }

    func testNoChoiceIsGreyedOutForGood() {
        let app = XCUIApplication()
        app.launchArguments = ["-settings.transcribeOnDevice", "NO"]
        app.launch()

        let settings = app.buttons["home.settings"]
        XCTAssertTrue(settings.waitForExistence(timeout: 10))
        settings.tap()
        XCTAssertTrue(app.buttons["settings.back"].waitForExistence(timeout: 5))

        // The two that may be greyed out, because they depend on the device: Apple's speech model and Apple's
        // language model (PROPOSED_EngineApple and PROPOSED_SummaryApple in Text.swift).
        let dependsOnDevice: Set<String> = ["Apple on-device", "On this device — Apple model"]
        XCTAssertTrue(app.buttons["Apple on-device"].exists, "the engine choices are on screen, so the check below looks at them")

        // The list builds its rows as they scroll into view, so look, scroll and look again to the bottom.
        var greyedOut = Set<String>()
        var sawSummaryChoice = false
        for _ in 0..<8 {
            for button in app.buttons.allElementsBoundByIndex where !button.isEnabled {
                greyedOut.insert(button.label)
            }
            if app.buttons["On this device — Apple model"].exists { sawSummaryChoice = true }
            app.swipeUp()
        }
        XCTAssertTrue(sawSummaryChoice, "the summary choices were scrolled past, so they were looked at too")
        XCTAssertEqual(greyedOut.subtracting(dependsOnDevice).sorted(), [],
                       "Settings shows a choice nobody can pick")
    }
}
