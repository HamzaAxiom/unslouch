---
name: "Unslouch Fluent Dark"
description: "Calm, dark-mode-first Windows 11 Fluent Design system for a quiet personal posture habit tool."
---

## Overview

Unslouch is a personal habit tool for Windows 11 that runs quietly in the background all day. The interface follows native Windows 11 Fluent Design principles: dark mode first, calm and quiet, with few words, 8px rounded corners, thin 1px borders, and a single calm blue accent. It avoids medical framing, marketing copy, gradients, glowing effects, and decorative imagery.

## Colors

The palette is anchored on a calm slate-blue accent (`#4E8FD0` seed) paired with deep neutral charcoal surfaces for dark-mode-first desktop comfort. Semantic green (`good`) is reserved exclusively for good posture (`Sitting well`), and semantic amber (`warning`) is reserved exclusively for posture warnings, always paired with an icon or text label.

```yaml
colors:
  light:
    primary: "#3E6188"
    on-primary: "#F7F9FF"
    primary-container: "#A8CCF8"
    on-primary-container: "#1D4469"
    secondary: "#536071"
    on-secondary: "#F7F9FF"
    secondary-container: "#D6E4F7"
    on-secondary-container: "#465363"
    error: "#A83836"
    on-error: "#FFF7F6"
    error-container: "#FA746F"
    on-error-container: "#6E0A12"
    surface: "#FCF9F8"
    surface-dim: "#DBDAD9"
    surface-bright: "#FCF9F8"
    surface-container-lowest: "#FFFFFF"
    surface-container-low: "#F6F3F2"
    surface-container: "#F0EDED"
    surface-container-high: "#EAE8E7"
    surface-container-highest: "#E4E2E2"
    on-surface: "#323232"
    on-surface-variant: "#5F5F5F"
    outline: "#7B7A7A"
    outline-variant: "#B3B2B1"
    good: "#006C49"
    on-good: "#FFFFFF"
    good-container: "#8CF7C3"
    on-good-container: "#002113"
    warning: "#825500"
    on-warning: "#FFFFFF"
    warning-container: "#FFDDB2"
    on-warning-container: "#291800"
  dark:
    primary: "#AEC9EB"
    on-primary: "#27425E"
    primary-container: "#3A5471"
    on-primary-container: "#D2E5FF"
    secondary: "#BAC8DB"
    on-secondary: "#354151"
    secondary-container: "#303C4C"
    on-secondary-container: "#B3C0D3"
    error: "#FA746F"
    on-error: "#490006"
    error-container: "#871F21"
    on-error-container: "#FF9993"
    surface: "#0E0E0E"
    surface-dim: "#0E0E0E"
    surface-bright: "#2C2C2C"
    surface-container-lowest: "#000000"
    surface-container-low: "#131313"
    surface-container: "#191A1A"
    surface-container-high: "#1F2020"
    surface-container-highest: "#252626"
    on-surface: "#E7E5E5"
    on-surface-variant: "#ACABAA"
    outline: "#767575"
    outline-variant: "#484848"
    good: "#70DBA8"
    on-good: "#003824"
    good-container: "#005236"
    on-good-container: "#8CF7C3"
    warning: "#FFB94E"
    on-warning: "#452B00"
    warning-container: "#624000"
    on-warning-container: "#FFDDB2"
```

## Typography

Because Segoe UI Variable is a Windows system font unavailable on Google Fonts, **Alata** (headline), **Instrument Sans** (body), and **Spline Sans Mono** (tabular timestamps and durations) serve as the web-rendered substitutes. Sizes are generous and open so text remains legible when enlarged or scaled.

```yaml
typography:
  display-lg:
    fontFamily: "Alata"
    fontSize: 40px
    fontWeight: 400
    lineHeight: 48px
    letterSpacing: -0.5px
  display-lg-mobile:
    fontFamily: "Alata"
    fontSize: 30px
    fontWeight: 400
    lineHeight: 38px
    letterSpacing: -0.25px
  headline-lg:
    fontFamily: "Alata"
    fontSize: 28px
    fontWeight: 400
    lineHeight: 36px
    letterSpacing: -0.25px
  headline-md:
    fontFamily: "Alata"
    fontSize: 22px
    fontWeight: 400
    lineHeight: 28px
    letterSpacing: 0px
  title-lg:
    fontFamily: "Instrument Sans"
    fontSize: 18px
    fontWeight: 600
    lineHeight: 24px
    letterSpacing: 0px
  title-md:
    fontFamily: "Instrument Sans"
    fontSize: 16px
    fontWeight: 600
    lineHeight: 22px
    letterSpacing: 0px
  body-lg:
    fontFamily: "Instrument Sans"
    fontSize: 16px
    fontWeight: 400
    lineHeight: 24px
    letterSpacing: 0px
  body-md:
    fontFamily: "Instrument Sans"
    fontSize: 14px
    fontWeight: 400
    lineHeight: 20px
    letterSpacing: 0px
  label-lg:
    fontFamily: "Instrument Sans"
    fontSize: 14px
    fontWeight: 500
    lineHeight: 20px
    letterSpacing: 0px
  label-md:
    fontFamily: "Instrument Sans"
    fontSize: 12px
    fontWeight: 500
    lineHeight: 16px
    letterSpacing: 0.1px
  label-sm:
    fontFamily: "Instrument Sans"
    fontSize: 12px
    fontWeight: 500
    lineHeight: 14px
    letterSpacing: 0.2px
  mono-md:
    fontFamily: "Spline Sans Mono"
    fontSize: 13px
    fontWeight: 500
    lineHeight: 18px
    letterSpacing: 0px
```

## Layout & Spacing

The desktop window is 1100 x 720 with a fixed 36px Windows 11 title bar, a 216px left navigation rail (`surface-container-low`), and a main content pane (`surface-container`) using a responsive 12-column grid with 16px gutters and 24px page margins. A 4px / 8px spacing scale keeps all controls aligned and ensures text containers grow cleanly without clipping when enlarged.

```yaml
spacing:
  gutter-xs: 4px
  gutter-sm: 8px
  gutter-md: 16px
  gutter-lg: 24px
  gutter-xl: 32px
  section: 40px
  page-margin: 24px
```

## Elevation & Depth

Fluent tonal layering replaces heavy shadows: the window frame and navigation rail sit on `surface-container-low`, the active content workspace sits on `surface-container`, and cards or panels sit on `surface-container-high` with crisp 1px `outline-variant` borders. No drop shadows, gradients, or glowing effects are used.

## Shapes

All cards, buttons, inputs, navigation items, and dialog containers use 8px rounded corners (`DEFAULT`), with 4px (`sm`) for small badges or timeline segments and `full` for toggle switches and status dots.

```yaml
rounded:
  sm: 4px
  DEFAULT: 8px
  md: 8px
  lg: 12px
  full: 9999px
```

## Motion & Micro-interaction

Motion is quiet and restrained. Interactive controls respond in 100ms; state transitions and overlays ease in over 200ms. Nothing pulses, loops, or animates purely for decoration, and `prefers-reduced-motion` is respected.

```yaml
motion:
  state-change:
    duration: 100ms
    delay: 0ms
    timingFunction: ease-out
  surface-enter:
    duration: 200ms
    delay: 0ms
    timingFunction: cubic-bezier(0.2, 0, 0, 1)
  surface-exit:
    duration: 150ms
    delay: 0ms
    timingFunction: cubic-bezier(0.3, 0, 1, 1)
```

## Voice & Content Strategy

- **Tone**: Calm, quiet, matter-of-fact, non-medical. Use few words.
- **Capitalisation**: Sentence case for headings, buttons, navigation items, and labels.
- **Posture labels (exact)**: `Sitting well`, `Head forward`, `Leaning in`, `Slouching down`, `Leaning sideways`, `Uneven shoulders`. Two may be shown together when detected simultaneously.
- **Numbers**: Tabular numerals (`tabular-nums`) for all durations, percentages, and timestamps.

## Components

Component implementations live as individual HTML sticker sheet files in
`components/`. Each file contains the canonical, styled HTML components with
`<!-- COMPONENT: name -->` comment markers. Read each file before use.

- **Badge** → `@components/badge.html` — `badge-numeric`, `badge-dot`
- **Button** → `@components/button.html` — `button-primary`, `button-icon`, `button-with-icon`
- **Card** → `@components/card.html` — `card-elevated`, `card-action`, `card-interactive`, `card-interactive-2`
- **Tabs** → `@components/tabs.html` — `tabs-horizontal`, `tabs-with-icon`
- **Toggle** → `@components/toggle.html` — `toggle-standard`, `toggle-label`, `toggle-description`

## Do's and Don'ts

- **Do** use green (`good`) only for `Sitting well` and amber (`warning`) only for posture warnings, always paired with an icon or text label.
- **Do** keep text readable when enlarged (`min-h-*` containers, flexible wrapping, no clipped labels).
- **Don't** use gradients, glowing effects, stock photos, or marketing text.
- **Don't** use medical terminology or diagnostic claims.
