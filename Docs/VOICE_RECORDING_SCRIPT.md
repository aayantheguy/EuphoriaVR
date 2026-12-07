# Chapter I voice recording script

One separate mono WAV per line, 48 kHz PCM 16-bit preferred. Name files exactly as below, and place under Assets/Resources/CampaignVoices/ with Unity .meta files. No player response recordings required. Missing audio deliberately falls back to silent timed progression; no subtitles or speech synthesis. Voice clip duration controls minimum dialogue beat length. Avoid music, effects and long leading/trailing silence.

### clerk_01_registration.wav
Clerk: Twelve hundred dollars, and a name for the record. Sign here, if you please.

### clerk_02_reminder.wav
Clerk: On the line at the bottom, if you please.

### clerk_03_registered.wav
Clerk: Number B-637. Keep that medal. I hope to see you in New York.

### deputy_01_stop.wav
Deputy: You there! Stop where you are!

### deputy_02_pursuit.wav
Deputy: He's making for the main street!

### friend_01_recognition.wav
Old friend: ...Wait. Is that really you?

### friend_02_memory.wav
Old friend: I thought you'd left for good. We used to share whatever we had.

### friend_03_demand.wav
Old friend: Hunger happened. Promises don't pay for supper. Hand over what you've got.

### friend_04_warning.wav
Old friend: Then don't make me ask again.

### friend_05_fight.wav
Old friend: I'm sorry it came to this.

### friend_06_interrupt.wav
Old friend: I thought we knew each other better than that.

### friend_07_provoked.wav
Old friend: After all this time... is that how you greet me?

### friend_08_bark.wav
Old friend: You always did have a stubborn streak.

### friend_09_defeat.wav
Old friend: Enough. Just take it... and go.


## Deferred protagonist recordings (not wired yet)
User has postponed voice acting; the NPC speech bubble is the active presentation. Preserve all above clips for later recording. Player lines previously drafted:

| Clip | Line |
|---|---|
| player_01_registration | I'm here to enter the race. |
| player_02_medal | Thank you. I'll see you in New York. |
| player_03_recognition | Wait... is that you? It's been a hell of a long time. |
| player_04_memory | Heh... those were different times, weren't they? |
| player_05_concern | What happened to you, man? |
| player_06_refusal | I'm not giving you a damn thing. Not like this. |
| player_07_warning | Come on. Don't make me do this. |
| player_08_fight | You really haven't changed, have you? |
| player_09_defeat | Goddammit... it didn't have to end like this. |
| player_10_purse | What the hell were you carrying? |
| player_11_escape | Shit! The deputies! |
| player_12_escaped | That was too damn close. |

Optional nonverbal clips: player_punch_01, player_punch_02, player_hurt_01, player_hurt_02, player_hurt_03, player_exhausted, player_nearmiss. 

Restored NPC branch IDs (record later if desired): clerk_route, clerk_prize, clerk_sign, friend_choice_prompt, friend_demand_remember, friend_demand_trouble. Their text is in CampaignChapter.cs. The original voice-only note above is superseded: missing audio now displays overhead speech, and response choices are restored.
