# Speech

Holding Super says a request instead of typing it. The compositor notices the hold (`voice_hold_ms`, 500 by default, 0 turns it off), opens the query box and sends `voice` events (`started`, `stopped`, `cancelled`); the shell records while the key is held and puts the words into the box, where they can be corrected before Enter.

`auto-voice listen -- <recorder...>` (`Voice/`) runs the recorder it is given (`pw-record` as the user that owns the sound server), stops it when its own input ends, and prints what was said. Recognition is whisper.cpp through Whisper.net on the CPU, so nothing spoken leaves the computer. The model (about 150 MB) is not in the image; it is downloaded on first use into the data folder. It is a program of its own so that the large native library is loaded only while someone speaks.
