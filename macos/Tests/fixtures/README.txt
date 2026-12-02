Synthetic speech for the offline bundle verification test, generated on macOS.
16 kHz, 16-bit signed PCM, mono. No microphone or personal recording was used.

thai.wav: Kanya voice, "สวัสดีค่ะ วันนี้อากาศดีมาก"
english.wav: Samantha voice, "The meeting is scheduled for Friday morning."

Regenerate from the repository root on a Mac with those voices installed:
say -v Kanya -o /tmp/local-th-en-thai.aiff 'สวัสดีค่ะ วันนี้อากาศดีมาก'
afconvert -f WAVE -d LEI16@16000 -c 1 /tmp/local-th-en-thai.aiff macos/Tests/fixtures/thai.wav
say -v Samantha -o /tmp/local-th-en-english.aiff 'The meeting is scheduled for Friday morning.'
afconvert -f WAVE -d LEI16@16000 -c 1 /tmp/local-th-en-english.aiff macos/Tests/fixtures/english.wav
