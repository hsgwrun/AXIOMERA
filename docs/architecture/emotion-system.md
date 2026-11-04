# Chitose Emotion System

## Responsibility boundary

- `Chitose.Core.Emotion` defines emotion values, persistent mood, short-lived session emotion, sanitized context, and expression contracts.
- `Axiomera.Runtime.Emotion` owns background scheduling, JSON persistence, event intake, context permission gating, decay, reset, and expression dispatch.
- Desktop/voice/subtitle/character adapters consume `IEmotionExpressionSink`; the emotion system does not depend on WPF or a specific TTS/Live2D implementation.

Both projects remain separate assemblies in the same process. This is not a separate service or process.

## State model

- Session emotion is ephemeral and scoped to a conversation/session.
- Persistent mood is stored separately from ordinary memories and chat transcripts.
- The diagnostic snapshot is for a future explicit settings/debug surface; it is not injected into user-facing dialogue.
- Emotion values are bounded to 0–100. The model is an expression-control simulation, not evidence of subjective experience.

## Evaluation triggers

- Conversation response and important runtime events enqueue sanitized event kinds.
- A lightweight timer applies gradual decay and evaluates context.
- Evaluation is rate limited. Context collection and evaluation failures are isolated from the foreground conversation.
- Event payload content is not retained: only an allow-listed event kind is queued.

## Environmental context and privacy

- Local time, weekday and season use the local system clock.
- Weather, temperature, indoor sensors and device signals are optional providers.
- Every optional source must have an individual permission entry. The provider never resolves location, scans devices, or probes a network by itself.
- Missing or denied sources remain absent; no value is guessed.
- Weather should use a user-configured region, not inferred location.

## User controls

- `ResetAsync` clears the long-term mood and current session emotion.
- `GetDiagnosticSnapshot` is a programmatic diagnostic seam. A user-facing inspect control must be added by the Desktop layer with an explicit disclosure decision.
- No emotion is announced proactively in normal conversation.

## Current limitations

- The default evaluator is deterministic and conservative. It does not invoke an LLM or label real user sentiment yet.
- Conversation event classification is not connected. Ordinary `ConversationResponded` events are ignored. A future consent-aware classifier may emit only an allow-listed sanitized event kind; it must not retain raw conversation text in the mood store.
- No weather, indoor sensor, or device integration is wired by default. This avoids background collection without explicit user configuration.
- Voice prosody, subtitle timing and Live2D animation adapters are contracts only; no TTS or character renderer is connected by this change.
