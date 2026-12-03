# Design Tokens

## Overview

This document defines the design tokens extracted from the EduHub Figma design system. Design tokens are the visual design atoms of the system — specifically named entities that store visual design attributes.

**Last Updated:** 2026-11-27  
**Figma Source:** rIcoWLJU7zcDSsrV9ME6Jf

---

## Status

- ✅ **Button tokens** — Observed from node 1:6407
- ⏳ **Color palette** — Pending extraction
- ⏳ **Typography scale** — Pending extraction
- ⏳ **Spacing scale** — Pending extraction
- ⏳ **Border radius scale** — Pending extraction
- ⏳ **Shadow/elevation tokens** — Pending extraction

---

## Button Tokens (Observed)

### Primary Button

**Source:** Node 1:6407 in Figma  
**Status:** Observed properties from actual design

| Token | Value | CSS Variable Proposal |
|-------|-------|----------------------|
| Background Color | `#5B50E8` | `--btn-primary-bg` |
| Text Color | `#FFFFFF` | `--btn-primary-text` |
| Font Family | Inter | `--btn-font-family` |
| Font Size | 13px | `--btn-font-size` |
| Font Weight | 600 | `--btn-font-weight` |
| Border Radius | 8px | `--btn-border-radius` |
| Horizontal Padding | 18px | `--btn-padding-x` |
| Content Alignment | centered | — |

### Implementation Notes

- Font weight 600 (Semi Bold) requires the Inter Semi Bold font file
- Border radius 8px is consistent with modern UI conventions
- Horizontal padding 18px provides comfortable touch targets
- Primary color `#5B50E8` is a vibrant purple, suggesting a modern brand identity

---

## Color Palette (Proposed)

### Primary Colors

| Token Name | Hex Value | Usage | Status |
|------------|-----------|-------|--------|
| Primary | `#5B50E8` | Primary actions, links, focus states | Observed |
| Primary Dark | TBD | Hover states for primary buttons | Proposed |
| Primary Light | TBD | Backgrounds, subtle highlights | Proposed |

### Neutral Colors

| Token Name | Hex Value | Usage | Status |
|------------|-----------|-------|--------|
| White | `#FFFFFF` | Button text, card backgrounds | Observed |
| Black | TBD | Body text | Proposed |
| Gray 100-900 | TBD | Borders, backgrounds, secondary text | Proposed |

### Semantic Colors

| Token Name | Hex Value | Usage | Status |
|------------|-----------|-------|--------|
| Success | TBD | Success messages, completion states | Proposed |
| Warning | TBD | Warning messages, alerts | Proposed |
| Error | TBD | Error messages, validation | Proposed |
| Info | TBD | Informational messages | Proposed |

---

## Typography Scale (Proposed)

### Font Families

| Token Name | Value | Usage | Status |
|------------|-------|-------|--------|
| Primary Font | Inter | UI text, buttons, labels | Observed |
| Heading Font | TBD | Page headings, titles | Proposed |
| Monospace Font | TBD | Code snippets, technical content | Proposed |

### Font Sizes

| Token Name | Value | Usage | Status |
|------------|-------|-------|--------|
| Button | 13px | Button labels | Observed |
| Body | TBD | Paragraph text | Proposed |
| Heading 1-6 | TBD | Hierarchical headings | Proposed |
| Caption | TBD | Small print, metadata | Proposed |

### Font Weights

| Token Name | Value | Usage | Status |
|------------|-------|-------|--------|
| Semi Bold | 600 | Buttons, emphasis | Observed |
| Regular | TBD | Body text | Proposed |
| Bold | TBD | Headings, strong emphasis | Proposed |

---

## Spacing Scale (Proposed)

| Token Name | Value | Usage | Status |
|------------|-------|-------|--------|
| Spacing XS | TBD | Tight spacing | Proposed |
| Spacing SM | TBD | Component internal spacing | Proposed |
| Spacing MD | TBD | Standard spacing | Proposed |
| Spacing LG | TBD | Section spacing | Proposed |
| Spacing XL | TBD | Page-level spacing | Proposed |

---

## Border Radius Scale (Proposed)

| Token Name | Value | Usage | Status |
|------------|-------|-------|--------|
| Radius Default | 8px | Buttons, cards, inputs | Observed |
| Radius Small | TBD | Badges, tags | Proposed |
| Radius Large | TBD | Modals, panels | Proposed |
| Radius Full | TBD | Circular elements, pills | Proposed |

---

## Shadow/Elevation Tokens (Proposed)

| Token Name | Value | Usage | Status |
|------------|-------|-------|--------|
| Shadow SM | TBD | Hover states, subtle elevation | Proposed |
| Shadow MD | TBD | Cards, dropdowns | Proposed |
| Shadow LG | TBD | Modals, dialogs | Proposed |
| Shadow XL | TBD | High-priority overlays | Proposed |

---

## Next Steps

1. **Extract color palette** — Use Figma variable definitions or sample representative screens
2. **Extract typography scale** — Identify all text styles across key screens
3. **Extract spacing scale** — Measure consistent gaps and padding patterns
4. **Extract shadows** — Document elevation system from cards and overlays
5. **Map to Bootstrap 5** — Create CSS variable overrides for Bootstrap theming
6. **Validate with design team** — Confirm extracted tokens match design intent

---

## Bootstrap 5 Integration

Once tokens are finalized, they will be mapped to Bootstrap 5 CSS custom properties:

```css
:root {
  /* Primary colors */
  --bs-primary: #5B50E8;
  --bs-body-bg: #FFFFFF;
  
  /* Typography */
  --bs-body-font-family: Inter, sans-serif;
  --bs-btn-font-size: 13px;
  --bs-btn-font-weight: 600;
  
  /* Border radius */
  --bs-border-radius: 8px;
  
  /* Spacing (button example) */
  --bs-btn-padding-x: 18px;
}
```

**Note:** Final implementation requires complete token extraction and design team approval.
