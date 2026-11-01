# AXIOMERA desktop architecture

**Status:** Initial proposal based on the product vision  
**Date:** 2026-11-01

## Product intent

AXIOMERA is a desktop AI companion. It stays visible on the user's PC, runs its AI locally, and lets that AI act through local tools such as file operations and desktop input.

## Starting shape

- **Desktop shell:** WPF companion window in the signed-in Windows session. The shell is draggable and stays on top.
- **Local model connection:** Use an OpenAI-compatible HTTP endpoint bound to loopback. Keep the model runtime replaceable; the user can choose the local inference app and model that fit the PC.
- **Agent:** A local coordinator receives a user goal, asks the model for the next step, and invokes registered AXIOMERA tools.
- **Tools:** File access and screen, keyboard, and mouse interaction are separate adapters. The model requests typed tool actions; it does not call operating-system APIs directly.

## Autonomy and user control

Autonomous work should be possible inside permissions the user has granted. Make active work visible, provide an immediate pause/stop control, and let the user limit file access to selected locations. Require confirmation for destructive file operations by default. Keep screen and input control off until the user enables it.

## Current prototype boundary

The desktop shell can list local models and chat through a loopback OpenAI-compatible API. It does not read or write user files, capture the screen, or send keyboard or mouse input.

## Decisions for the first computer-operation milestone

1. Which folders should AXIOMERA be allowed to access?
2. Should file edits be proposed for review or applied autonomously within selected folders?
3. What exact desktop actions should the first mouse/keyboard tool support?
4. How should the user pause, stop, inspect, and undo an action?

The local model/runtime can be selected independently from the AXIOMERA tool layer.
