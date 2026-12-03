import AppKit

final class SettingsWindow: NSWindowController, NSWindowDelegate {
    var onSave: ((HotkeyConfiguration) -> Void)?
    var onClose: (() -> Void)?
    private let thai = NSPopUpButton()
    private let english = NSPopUpButton()
    private let validation = NSTextField(wrappingLabelWithString: "")
    private let saveButton = NSButton(title: "Save settings", target: nil, action: nil)

    init() {
        let window = NSWindow(contentRect: NSRect(x: 0, y: 0, width: 490, height: 440),
                              styleMask: [.titled, .closable], backing: .buffered, defer: false)
        super.init(window: window)
        window.title = "Local TH-EN Settings"; window.delegate = self; window.isReleasedWhenClosed = false
        let title = NSTextField(labelWithString: "Dictation shortcuts")
        title.font = .systemFont(ofSize: 22, weight: .semibold)
        let detail = NSTextField(wrappingLabelWithString: "Choose a different hold-to-speak key for each language. Selected keys are reserved until you pause dictation. Changes apply immediately after saving.")
        for picker in [thai, english] {
            for hotkey in DictationHotkey.allCases { picker.addItem(withTitle: hotkey.title); picker.lastItem?.tag = Int(hotkey.rawValue) }
            picker.target = self; picker.action = #selector(validate)
        }
        let thRow = NSStackView(views: [NSTextField(labelWithString: "Thai"), thai])
        let enRow = NSStackView(views: [NSTextField(labelWithString: "English"), english])
        thRow.spacing = 24; enRow.spacing = 24
        validation.textColor = .systemRed; validation.font = .systemFont(ofSize: 12)
        let reset = NSButton(title: "Restore defaults", target: self, action: #selector(resetDefaults))
        saveButton.target = self; saveButton.action = #selector(save)
        saveButton.keyEquivalent = "\r"
        let actions = NSStackView(views: [reset, saveButton]); actions.spacing = 14
        let models = NSTextField(wrappingLabelWithString: "Included offline: Typhoon Nemotron for Thai, Whisper tiny for English, and Qwen2.5 0.5B for English cleanup and optional Thai-to-English translation. Enable Auto translate Thai to English in the main window.")
        models.textColor = .secondaryLabelColor; models.font = .systemFont(ofSize: 12)
        let stack = NSStackView(views: [title, detail, thRow, enRow, validation, actions, models])
        stack.orientation = .vertical; stack.alignment = .leading; stack.spacing = 16
        stack.translatesAutoresizingMaskIntoConstraints = false; window.contentView!.addSubview(stack)
        NSLayoutConstraint.activate([
            stack.leadingAnchor.constraint(equalTo: window.contentView!.leadingAnchor, constant: 24),
            stack.trailingAnchor.constraint(equalTo: window.contentView!.trailingAnchor, constant: -24),
            stack.topAnchor.constraint(equalTo: window.contentView!.topAnchor, constant: 24),
            detail.widthAnchor.constraint(equalTo: stack.widthAnchor), models.widthAnchor.constraint(equalTo: stack.widthAnchor),
            validation.widthAnchor.constraint(equalTo: stack.widthAnchor)])
    }
    required init?(coder: NSCoder) { fatalError("Not supported") }

    func present(_ configuration: HotkeyConfiguration) {
        thai.selectItem(withTag: Int(configuration.thai.rawValue))
        english.selectItem(withTag: Int(configuration.english.rawValue))
        validate(); window?.center(); showWindow(nil); NSApp.activate(ignoringOtherApps: true)
    }
    private var selection: HotkeyConfiguration {
        HotkeyConfiguration(thai: DictationHotkey(rawValue: UInt16(thai.selectedTag()))!,
                            english: DictationHotkey(rawValue: UInt16(english.selectedTag()))!)
    }
    @objc private func validate() {
        saveButton.isEnabled = selection.isValid
        validation.stringValue = selection.isValid ? "" : "Thai and English must use different keys."
    }
    @objc private func resetDefaults() {
        thai.selectItem(withTag: Int(HotkeyConfiguration.defaults.thai.rawValue))
        english.selectItem(withTag: Int(HotkeyConfiguration.defaults.english.rawValue)); validate()
    }
    @objc private func save() {
        guard selection.isValid else { return }
        onSave?(selection); window?.orderOut(nil); onClose?()
    }
    func windowShouldClose(_ sender: NSWindow) -> Bool { sender.orderOut(nil); onClose?(); return false }
}
