# AXIOMERA desktop architecture

**Status:** Initial proposal based on the product vision  
**Date:** 2026-11-01

## Product intent

AXIOMERA is a desktop AI companion. It stays visible on the user's PC, hosts or connects to an AI runtime, and lets that AI act through local tools such as file operations and desktop input.

## Starting shape

- **Desktop shell:** WPF companion window in the signed-in Windows session. The first shell is draggable and stays on top.
- **Agent:** A local coordinator that receives a user goal, asks the model for the next step, and invokes registered AXIOMERA tools.
- **Model runtime:** Local execution is the preferred direction. Keep the model interface replaceable so the exact runtime can be selected after checking the target PC's hardware.
- **Tools:** File access and screen, keyboard, and mouse interaction are separate adapters. The model requests typed tool actions; it does not call operating-system APIs directly.

## Autonomy and user control

Autonomous work should be possible inside permissions the user has granted. Make active work visible, provide an immediate pause/stop control, and let the user limit file access to selected locations. Require confirmation for destructive file operations by default. Keep screen and input control off until the user enables it.

## Current prototype boundary

The desktop shell is present. It does not load a model, read or write user files, capture the screen, or send keyboard or mouse input.

## Decisions for the first functional milestone

1. Which local model/runtime can run comfortably on the target PC?
2. Should the agent and UI run in one process or should the agent be isolated?
3. Which file locations can the first tool access?
4. What exact desktop actions should the first mouse/keyboard tool support?
5. How should the user pause, stop, inspect, and undo an action?

Add integrations after a concrete workflow is chosen.
