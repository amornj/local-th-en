import AppKit
import AVFoundation
import ApplicationServices

final class AppDelegate: NSObject, NSApplicationDelegate, NSWindowDelegate {
    private var statusItem: NSStatusItem!
    private var window: NSWindow!
    private let statusLabel = NSTextField(labelWithString: "Loading bundled models…")
    private let permissionLabel = NSTextField(wrappingLabelWithString: "")
    private let shortcutLabel = NSTextField(wrappingLabelWithString: "")
    private let thaiShortcutMenu = NSMenuItem()
    private let englishShortcutMenu = NSMenuItem()
    private lazy var settingsWindow = SettingsWindow()
    private var settingsOpen = false
    private var hotkeys = HotkeyConfiguration.load()
    private let transcript = NSTextView()
    private let recordThai = RecordingButton(language: "Thai")
    private let recordEnglish = RecordingButton(language: "English")
    private let pauseButton = NSButton(title: "Pause", target: nil, action: nil)
    private let typingTestButton = NSButton(title: "Test text insertion…", target: nil, action: nil)
    private let copyPreference = NSButton(checkboxWithTitle: "Copy completed text to clipboard", target: nil, action: nil)
    private let insertPreference = NSButton(checkboxWithTitle: "Insert into the original text field", target: nil, action: nil)
    private let translatePreference = NSButton(checkboxWithTitle: "Auto translate Thai to English", target: nil, action: nil)
    private let keyboard = KeyboardMonitor()
    private let recorder = AudioRecorder()
    private let speech = SpeechService()
    private var permissionTimer: Timer?
    private var captureTimer: Timer?
    private var ready = false
    private var paused = false
    private var processing = false
    private var recording: DictationMode?
    private var destination: TextDestination?
    private var buttonDestination: TextDestination?
    private var lastExternalPID: pid_t?
    private var destinationError: String?
    private var typingTestTimer: Timer?
    private var typingTestCountdown: Int?
    private var testingInsertion = false
    private var usesShortcut = false
    private var status = "Loading bundled models…"
    private var color: NSColor = .secondaryLabelColor
    private var flash: DispatchWorkItem?

    func applicationDidFinishLaunching(_ notification: Notification) {
        // A second launch should reveal the existing app, never start duplicate models/hooks.
        if let other = NSRunningApplication.runningApplications(withBundleIdentifier: Bundle.main.bundleIdentifier ?? "com.amornj.localthen")
            .first(where: { $0.processIdentifier != ProcessInfo.processInfo.processIdentifier }) {
            other.activate(options: []); NSApp.terminate(nil); return
        }
        UserDefaults.standard.register(defaults: ["autoCopy": true, "autoInsert": true, "autoTranslateThai": false])
        keyboard.configure(hotkeys)
        makeMenu(); makeWindow(); updateShortcutLabels()
        keyboard.changed = { [weak self] mode, down in
            // Return from the event tap before audio setup or Accessibility calls.
            DispatchQueue.main.async {
                if down { self?.begin(mode, shortcut: true) }
                else if self?.recording == mode { self?.finish() }
            }
        }
        keyboard.interrupted = { [weak self] in
            DispatchQueue.main.async { self?.cancelRecording("Recording cancelled because keyboard monitoring was interrupted.") }
        }
        recorder.onAudio = { [weak speech] data in speech?.audio(data) }
        recorder.onError = { [weak self] error in self?.cancelRecording(error) }
        speech.onReady = { [weak self] in
            guard let self else { return }; self.ready = true
            self.setStatus(self.paused ? "Paused. Your selected keys work normally." : "Ready when you are",
                           color: self.paused ? .secondaryLabelColor : .systemBlue)
            self.updatePermissions()
        }
        speech.onPartial = { [weak self] text in self?.transcript.string = text }
        speech.onResult = { [weak self] response in self?.completed(response) }
        speech.onError = { [weak self] error in
            guard let self else { return }; self.recorder.stop(); self.captureTimer?.invalidate()
            self.recording = nil; self.processing = false; self.ready = false; self.destination = nil
            self.setStatus(error, color: .systemRed)
        }
        permissionTimer = Timer.scheduledTimer(withTimeInterval: 2, repeats: true) { [weak self] _ in self?.updatePermissions() }
        NSWorkspace.shared.notificationCenter.addObserver(self, selector: #selector(sleeping),
            name: NSWorkspace.willSleepNotification, object: nil)
        NSWorkspace.shared.notificationCenter.addObserver(self, selector: #selector(frontmostChanged(_:)),
            name: NSWorkspace.didActivateApplicationNotification, object: nil)
        rememberExternalApplication(NSWorkspace.shared.frontmostApplication)
        updatePermissions(); showWindow(); speech.load()
    }

    private func makeMenu() {
        let mainMenu = NSMenu()
        let appItem = NSMenuItem(); mainMenu.addItem(appItem)
        let appMenu = NSMenu(); appItem.submenu = appMenu
        appMenu.addItem(withTitle: "Show Local TH-EN", action: #selector(showWindow), keyEquivalent: "0").target = self
        appMenu.addItem(withTitle: "Settings…", action: #selector(showSettings), keyEquivalent: ",").target = self
        appMenu.addItem(withTitle: "Quit Local TH-EN", action: #selector(quit), keyEquivalent: "q").target = self
        let editItem = NSMenuItem(); mainMenu.addItem(editItem)
        let edit = NSMenu(title: "Edit"); editItem.submenu = edit
        edit.addItem(withTitle: "Copy", action: #selector(NSText.copy(_:)), keyEquivalent: "c")
        edit.addItem(withTitle: "Select All", action: #selector(NSText.selectAll(_:)), keyEquivalent: "a")
        NSApp.mainMenu = mainMenu
        statusItem = NSStatusBar.system.statusItem(withLength: NSStatusItem.variableLength)
        let menu = NSMenu()
        menu.addItem(withTitle: "Local TH-EN", action: #selector(showWindow), keyEquivalent: "").target = self
        menu.addItem(.separator())
        menu.addItem(thaiShortcutMenu); menu.addItem(englishShortcutMenu)
        menu.addItem(.separator())
        menu.addItem(withTitle: "Pause / Resume", action: #selector(togglePause), keyEquivalent: "").target = self
        menu.addItem(withTitle: "Reload models", action: #selector(reload), keyEquivalent: "").target = self
        menu.addItem(withTitle: "Show window", action: #selector(showWindow), keyEquivalent: "").target = self
        menu.addItem(withTitle: "Settings…", action: #selector(showSettings), keyEquivalent: "").target = self
        menu.addItem(withTitle: "Test text insertion…", action: #selector(testInsertion), keyEquivalent: "").target = self
        menu.addItem(.separator())
        menu.addItem(withTitle: "Quit Local TH-EN", action: #selector(quit), keyEquivalent: "").target = self
        statusItem.menu = menu
        paintIcon()
    }

    private func makeWindow() {
        window = NSWindow(contentRect: NSRect(x: 0, y: 0, width: 640, height: 760),
                          styleMask: [.titled, .closable, .miniaturizable, .resizable], backing: .buffered, defer: false)
        window.title = "Local TH-EN"; window.delegate = self
        window.minSize = NSSize(width: 620, height: 740)
        window.isReleasedWhenClosed = false; window.center()
        guard let content = window.contentView else { return }
        let title = NSTextField(labelWithString: "Your voice. Your Mac.")
        title.font = .systemFont(ofSize: 27, weight: .semibold)
        let release = Bundle.main.object(forInfoDictionaryKey: "CFBundleShortVersionString") as? String ?? "Unknown"
        let build = Bundle.main.object(forInfoDictionaryKey: "CFBundleVersion") as? String ?? "Unknown"
        let version = NSTextField(labelWithString: "Version \(release) (build \(build))")
        version.font = .systemFont(ofSize: 12); version.textColor = .secondaryLabelColor
        let heading = row([title, version]); heading.alignment = .firstBaseline
        let subtitle = NSTextField(labelWithString: "Thai and English dictation, entirely offline.")
        subtitle.textColor = .secondaryLabelColor
        shortcutLabel.font = .systemFont(ofSize: 15, weight: .medium)
        statusLabel.font = .systemFont(ofSize: 13, weight: .medium)
        statusLabel.lineBreakMode = .byWordWrapping; statusLabel.maximumNumberOfLines = 3
        permissionLabel.font = .systemFont(ofSize: 12); permissionLabel.textColor = .secondaryLabelColor
        let mic = NSButton(title: "Enable microphone", target: self, action: #selector(requestMicrophone))
        let accessibility = NSButton(title: "Enable Accessibility", target: self, action: #selector(requestAccessibility))
        let inputMonitoring = NSButton(title: "Input Monitoring…", target: self, action: #selector(requestInputMonitoring))
        let settings = NSButton(title: "Settings…", target: self, action: #selector(showSettings))
        typingTestButton.target = self; typingTestButton.action = #selector(testInsertion)
        recordThai.target = self; recordThai.action = #selector(previewThai)
        recordEnglish.target = self; recordEnglish.action = #selector(previewEnglish)
        pauseButton.target = self; pauseButton.action = #selector(togglePause)
        let reloadButton = NSButton(title: "Reload models", target: self, action: #selector(reload))
        let scroll = NSScrollView(); scroll.hasVerticalScroller = true; scroll.borderType = .bezelBorder
        transcript.isEditable = false; transcript.isSelectable = true; transcript.isRichText = false
        transcript.font = .systemFont(ofSize: 17)
        transcript.textContainerInset = NSSize(width: 12, height: 12)
        transcript.autoresizingMask = [.width]; transcript.isVerticallyResizable = true
        transcript.textContainer?.widthTracksTextView = true
        scroll.documentView = transcript
        let copy = NSButton(title: "Copy text", target: self, action: #selector(copyText))
        let clear = NSButton(title: "Clear", target: self, action: #selector(clearText))
        for (button, key) in [(copyPreference, "autoCopy"), (insertPreference, "autoInsert"),
                              (translatePreference, "autoTranslateThai")] {
            button.state = UserDefaults.standard.bool(forKey: key) ? .on : .off
            button.target = self; button.action = #selector(savePreferences)
        }
        translatePreference.toolTip = "Translate completed Typhoon transcripts with the bundled Qwen model before copying or insertion. Applies only to Thai recordings."
        let note = NSTextField(wrappingLabelWithString: "Click a text field, then use a shortcut or Record button. The active button pulses red. Green means text is ready. Test text insertion gives you 10 seconds to click an editor, then types a Thai/English sample without recording. Closing keeps dictation in the menu bar.")
        note.font = .systemFont(ofSize: 12); note.textColor = .secondaryLabelColor
        let stack = NSStackView(views: [heading, subtitle, shortcutLabel, statusLabel, permissionLabel,
            row([mic, accessibility, inputMonitoring]), row([recordThai, recordEnglish, pauseButton, reloadButton]),
            scroll, row([copy, clear, typingTestButton, settings]), translatePreference, copyPreference, insertPreference, note])
        stack.orientation = .vertical; stack.alignment = .leading; stack.spacing = 12
        stack.translatesAutoresizingMaskIntoConstraints = false; content.addSubview(stack)
        NSLayoutConstraint.activate([
            stack.leadingAnchor.constraint(equalTo: content.leadingAnchor, constant: 26),
            stack.trailingAnchor.constraint(equalTo: content.trailingAnchor, constant: -26),
            stack.topAnchor.constraint(equalTo: content.topAnchor, constant: 24),
            stack.bottomAnchor.constraint(equalTo: content.bottomAnchor, constant: -24),
            scroll.widthAnchor.constraint(equalTo: stack.widthAnchor),
            scroll.heightAnchor.constraint(greaterThanOrEqualToConstant: 140),
            note.widthAnchor.constraint(equalTo: stack.widthAnchor),
            permissionLabel.widthAnchor.constraint(equalTo: stack.widthAnchor),
            shortcutLabel.widthAnchor.constraint(equalTo: stack.widthAnchor),
            statusLabel.widthAnchor.constraint(equalTo: stack.widthAnchor)
        ])
    }

    private func row(_ views: [NSView]) -> NSStackView {
        let row = NSStackView(views: views); row.orientation = .horizontal; row.spacing = 8; return row
    }

    private func setStatus(_ text: String, color: NSColor) {
        status = text; self.color = color; statusLabel.stringValue = text; statusLabel.textColor = color
        statusItem.button?.toolTip = "Local TH-EN — \(text)"
        updateControls(); paintIcon()
    }

    private func paintIcon(_ override: NSColor? = nil) {
        let image = NSImage(size: NSSize(width: 20, height: 20), flipped: false) { rect in
            (override ?? self.color).setFill()
            NSBezierPath(ovalIn: rect.insetBy(dx: 3, dy: 3)).fill()
            return true
        }
        image.isTemplate = false; statusItem.button?.image = image
        statusItem.button?.title = override != nil ? "✓" : (recording?.rawValue.uppercased() ?? (processing ? "…" : ""))
    }

    private func updateControls() {
        let permitted = AVCaptureDevice.authorizationStatus(for: .audio) == .authorized
        let canStart = ready && !paused && !processing && !testingInsertion
        recordThai.isEnabled = canStart; recordEnglish.isEnabled = canStart
        recordThai.setRecording(recording == .thai)
        recordEnglish.setRecording(recording == .english)
        if recording != nil {
            recordThai.isEnabled = recording == .thai; recordEnglish.isEnabled = recording == .english
        }
        keyboard.enabled = ready && !paused && !processing && !testingInsertion && !settingsOpen && permitted && AXIsProcessTrusted()
        typingTestButton.title = typingTestCountdown.map { "Cancel test (\($0)s)" } ?? "Test text insertion…"
        typingTestButton.isEnabled = recording == nil && !processing
        translatePreference.isEnabled = recording == nil && !processing && !testingInsertion
        pauseButton.title = paused ? "Resume" : "Pause"
    }

    private func updatePermissions() {
        let microphone = AVCaptureDevice.authorizationStatus(for: .audio) == .authorized
        let accessible = AXIsProcessTrusted()
        let monitoring = accessible && keyboard.start()
        let listening = CGPreflightListenEventAccess()
        let posting = CGPreflightPostEventAccess()
        permissionLabel.stringValue = "Microphone: \(microphone ? "enabled" : "needed")  ·  Accessibility: \(accessible ? "enabled" : "needed")\nInput Monitoring: \(listening ? "enabled" : "not granted")  ·  Shortcuts: \(monitoring ? "ready" : "unavailable")  ·  Text events: \(posting ? "enabled" : "needed")"
        if recording != nil && (!microphone || (!monitoring && usesShortcut)) {
            cancelRecording("Recording cancelled because a required permission changed.")
        }
        if !accessible { keyboard.stop() }
        updateControls()
    }

    private func begin(_ mode: DictationMode, shortcut: Bool) {
        guard ready, !paused, !processing, !testingInsertion, recording == nil else { return }
        guard AVCaptureDevice.authorizationStatus(for: .audio) == .authorized else {
            setStatus("Enable Microphone permission, then click Record to try again.", color: .systemOrange)
            requestMicrophone(); return
        }
        destination = nil; destinationError = nil
        if insertPreference.state == .on {
            do {
                destination = try shortcut ? TextDestination.capture() :
                    (buttonDestination ?? TextDestination.capture(pid: lastExternalPID, allowReturnFromApp: true))
            } catch { destinationError = error.localizedDescription }
        }
        buttonDestination = nil
        usesShortcut = shortcut
        recording = mode; transcript.string = ""
        speech.begin(mode, translateThai: translatePreference.state == .on)
        do {
            try recorder.start()
            setStatus("Listening in \(mode.title)… \(shortcut ? "Release the key" : "Click Stop") to finish.", color: .systemYellow)
            captureTimer = Timer.scheduledTimer(withTimeInterval: 120, repeats: false) { [weak self] _ in self?.finish() }
        } catch {
            speech.cancel(); recording = nil; destination = nil; setStatus(error.localizedDescription, color: .systemRed)
        }
    }

    private func finish() {
        guard let mode = recording else { return }
        let translating = mode == .thai && translatePreference.state == .on
        recorder.stop(); captureTimer?.invalidate(); recording = nil; processing = true
        setStatus(translating ? "Recognizing Thai and translating to English…" : "Recognizing and preparing your text…",
                  color: .systemOrange)
        speech.finish()
    }

    private func completed(_ response: [String: Any]) {
        let text = response["text"] as? String ?? ""
        let cleaned = response["cleaned"] as? Bool ?? false
        transcript.string = text
        guard !text.isEmpty else {
            processing = false; destination = nil
            setStatus("No speech detected. Ready to try again.", color: .systemBlue); return
        }
        if response["translation_requested"] as? Bool == true && response["translated"] as? Bool != true {
            processing = false; destination = nil; destinationError = nil
            setStatus("Thai-to-English translation failed. Original Thai transcript is available to copy; please review it.",
                      color: .systemRed)
            return
        }
        if copyPreference.state == .on { copyText() }
        guard cleaned else {
            processing = false; destination = nil
            setStatus("English cleanup failed. Original transcript is available to copy; please review it.", color: .systemRed)
            return
        }
        let finished: (InsertionOutcome?) -> Void = { [weak self] outcome in
            guard let self else { return }
            self.processing = false; self.destination = nil
            let fallback = self.copyPreference.state == .on ? "Text copied; press ⌘V if needed." : "Use Copy text to paste."
            switch outcome {
            case .confirmed: self.setStatus("Text inserted and confirmed. Ready when you are.", color: .systemBlue)
            case .sent: self.setStatus("Text sent to the original field. Check that field. \(fallback)", color: .systemBlue)
            case .failed(let message): self.setStatus("\(message) \(fallback)", color: .systemOrange)
            case nil:
                if let error = self.destinationError { self.setStatus("\(error) \(fallback)", color: .systemOrange) }
                else { self.setStatus("Text ready. \(fallback)", color: .systemBlue) }
            }
            self.destinationError = nil
        }
        if insertPreference.state == .on, let destination {
            destination.insert(text) { finished($0) }
        } else { finished(nil) }
        flash?.cancel(); paintIcon(.systemGreen)
        let work = DispatchWorkItem { [weak self] in self?.paintIcon() }
        flash = work; DispatchQueue.main.asyncAfter(deadline: .now() + 0.5, execute: work)
    }

    private func cancelRecording(_ message: String) {
        guard recording != nil else { return }
        recorder.stop(); captureTimer?.invalidate(); recording = nil; destination = nil
        speech.cancel(); setStatus(message, color: .systemOrange)
    }

    @objc private func previewThai() { if recording == .thai { finish() } else { begin(.thai, shortcut: false) } }
    @objc private func previewEnglish() { if recording == .english { finish() } else { begin(.english, shortcut: false) } }
    @objc private func togglePause() {
        paused.toggle()
        if paused { cancelRecording("Paused") }
        setStatus(paused ? "Paused. Your selected keys work normally." :
            (processing ? "Recognizing and preparing your text…" : (ready ? "Ready when you are" : status)),
            color: paused ? .secondaryLabelColor : .systemBlue)
    }
    @objc private func sleeping() { cancelTypingTest(); cancelRecording("Recording cancelled when the Mac went to sleep.") }
    @objc private func reload() {
        guard !processing, !testingInsertion, recording == nil else { return }
        ready = false; destination = nil; setStatus("Loading bundled models…", color: .secondaryLabelColor); speech.load()
    }
    @objc private func copyText() {
        guard !transcript.string.isEmpty else { return }
        NSPasteboard.general.clearContents(); NSPasteboard.general.setString(transcript.string, forType: .string)
    }
    @objc private func clearText() { if recording == nil && !processing { transcript.string = "" } }
    @objc private func savePreferences() {
        UserDefaults.standard.set(copyPreference.state == .on, forKey: "autoCopy")
        UserDefaults.standard.set(insertPreference.state == .on, forKey: "autoInsert")
        UserDefaults.standard.set(translatePreference.state == .on, forKey: "autoTranslateThai")
    }
    private func updateShortcutLabels() {
        shortcutLabel.stringValue = "Hold \(hotkeys.thai.title) for Thai  ·  Hold \(hotkeys.english.title) for English"
        thaiShortcutMenu.title = "Hold \(hotkeys.thai.title) — Thai"
        englishShortcutMenu.title = "Hold \(hotkeys.english.title) — English"
    }
    @objc private func showSettings() {
        cancelTypingTest()
        cancelRecording("Recording cancelled to change settings.")
        settingsOpen = true; updateControls()
        settingsWindow.onSave = { [weak self] configuration in
            guard let self else { return }
            self.hotkeys = configuration; configuration.save(); self.keyboard.configure(configuration)
            self.updateShortcutLabels()
        }
        settingsWindow.onClose = { [weak self] in self?.settingsOpen = false; self?.updateControls() }
        settingsWindow.present(hotkeys)
    }
    @objc private func requestMicrophone() {
        if AVCaptureDevice.authorizationStatus(for: .audio) == .notDetermined {
            AVCaptureDevice.requestAccess(for: .audio) { [weak self] _ in DispatchQueue.main.async { self?.updatePermissions() } }
        } else { openSettings("Privacy_Microphone") }
    }
    @objc private func requestAccessibility() {
        let options = [kAXTrustedCheckOptionPrompt.takeUnretainedValue() as String: true] as CFDictionary
        _ = AXIsProcessTrustedWithOptions(options)
        if !CGPreflightPostEventAccess() { _ = CGRequestPostEventAccess() }
        openSettings("Privacy_Accessibility")
    }
    @objc private func requestInputMonitoring() {
        if !CGPreflightListenEventAccess() { _ = CGRequestListenEventAccess() }
        openSettings("Privacy_ListenEvent")
    }
    @objc private func testInsertion() {
        if typingTestCountdown != nil { cancelTypingTest(); return }
        guard recording == nil, !processing, !testingInsertion else { return }
        guard AXIsProcessTrusted() else {
            setStatus("Enable Accessibility, then run Test text insertion again.", color: .systemOrange)
            requestAccessibility(); return
        }
        testingInsertion = true; typingTestCountdown = 10; destination = nil; buttonDestination = nil
        setStatus("Typing test in 10 seconds. Click a text field in another app.", color: .systemBlue)
        typingTestTimer = Timer.scheduledTimer(withTimeInterval: 1, repeats: true) { [weak self] timer in
            guard let self, let count = self.typingTestCountdown else { timer.invalidate(); return }
            if count > 1 {
                self.typingTestCountdown = count - 1
                self.setStatus("Typing test in \(count - 1) seconds. Click a text field in another app.", color: .systemBlue)
                return
            }
            timer.invalidate(); self.typingTestTimer = nil; self.typingTestCountdown = nil
            self.processing = true; self.setStatus("Testing text insertion…", color: .systemOrange)
            do {
                let target = try TextDestination.capture()
                self.destination = target
                target.insert("Local TH-EN ทดสอบภาษาไทย English 😀.") { [weak self] outcome in
                    guard let self else { return }
                    self.processing = false; self.testingInsertion = false; self.destination = nil
                    switch outcome {
                    case .confirmed: self.setStatus("Typing test confirmed in the destination field.", color: .systemGreen)
                    case .sent: self.setStatus("Typing test sent. This editor does not expose its text; check the field.", color: .systemBlue)
                    case .failed(let message): self.setStatus("Typing test: \(message)", color: .systemOrange)
                    }
                }
            } catch {
                self.processing = false; self.testingInsertion = false
                self.setStatus("Typing test: \(error.localizedDescription)", color: .systemOrange)
            }
        }
    }
    private func cancelTypingTest() {
        guard typingTestCountdown != nil else { return }
        typingTestTimer?.invalidate(); typingTestTimer = nil; typingTestCountdown = nil; testingInsertion = false
        setStatus("Typing test cancelled.", color: .secondaryLabelColor)
    }
    private func openSettings(_ pane: String) {
        if let url = URL(string: "x-apple.systempreferences:com.apple.preference.security?\(pane)") { NSWorkspace.shared.open(url) }
    }
    private func rememberExternalApplication(_ app: NSRunningApplication?) {
        guard let app, app.processIdentifier != ProcessInfo.processInfo.processIdentifier else { return }
        lastExternalPID = app.processIdentifier
        if AXIsProcessTrusted() { MacTextInsertionAccess.shared.prepare(app.processIdentifier) }
    }
    @objc private func frontmostChanged(_ notification: Notification) {
        guard let app = notification.userInfo?[NSWorkspace.applicationUserInfoKey] as? NSRunningApplication else { return }
        if app.processIdentifier == ProcessInfo.processInfo.processIdentifier {
            if recording == nil && !processing, let pid = lastExternalPID {
                buttonDestination = try? TextDestination.capture(pid: pid, allowReturnFromApp: true)
            }
        } else { rememberExternalApplication(app) }
    }
    @objc func showWindow() {
        rememberExternalApplication(NSWorkspace.shared.frontmostApplication)
        window.makeKeyAndOrderFront(nil); NSApp.activate(ignoringOtherApps: true)
    }
    @objc private func quit() { NSApp.terminate(nil) }
    func windowShouldClose(_ sender: NSWindow) -> Bool { sender.orderOut(nil); return false }
    func applicationShouldHandleReopen(_ sender: NSApplication, hasVisibleWindows flag: Bool) -> Bool { showWindow(); return true }
    func applicationWillTerminate(_ notification: Notification) {
        permissionTimer?.invalidate(); captureTimer?.invalidate(); typingTestTimer?.invalidate()
        recorder.stop(); keyboard.stop(); speech.stop()
    }
}
