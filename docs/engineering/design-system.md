# Design System

This document records the visual system currently implemented in
`apps/web/src/theme.ts`, `apps/web/src/index.css`, and the React components. It
is a reference for consistency, not a proposal for a new design language.

## 1. Design Philosophy

Civil Site Intelligence uses a professional geospatial workspace style. Deep
forest green identifies the product and navigation, a lime accent marks primary
actions and selected states, and pale green-gray surfaces keep dense report and
evidence content readable. Maps and source evidence are the visual center of the
report rather than decorative dashboards.

The interface follows these implemented principles:

- Source status and limitations remain visible.
- Color supports meaning but never replaces text and icons.
- Important actions are clear without making missing data look dangerous.
- Dense technical information is separated into cards, module sections, and an
  evidence ledger.
- Desktop workspaces preserve room for maps; smaller screens reduce and stack
  navigation and panels.
- Light, dark, Windows forced-colors, keyboard focus, and reduced-motion behavior
  are part of the visual system.

## 2. Theme

Fluent UI React v9 uses `createLightTheme` and `createDarkTheme` with a custom
16-step green brand ramp. Repository CSS supplies the shell and report surfaces.
The selected theme is stored in local storage under `csi-theme` and applied with
`data-theme="dark"` on the root element.

### Light theme surfaces

- Application canvas: `#edf2ef`
- Panel/card surface: `#ffffff`
- Border/divider: `#d9e2dd`
- Muted text: `#61736c`
- Shell text: `#17352b`
- Default shell shadow: `0 12px 36px rgb(20 55 43 / 8%)`

### Dark theme surfaces

- Application canvas: `#0d1814`
- Panel/card surface: `#14231d`
- Border/divider: `#294139`
- Muted text: `#9eb1aa`
- Main text: `#e7f2ed`
- Default shell shadow: `0 12px 36px rgb(0 0 0 / 25%)`

### Borders, shadows, and radii

- Standard cards use a 1 px `--line` border, a 14 px radius, and a light
  `0 5px 20px rgb(20 55 43 / 4%)` shadow.
- Major hero/authentication panels use a 20 px radius and stronger depth.
- Map workbenches use a 16 px radius; common controls and list items use roughly
  7–11 px; status pills use a 20 px radius.
- Circular avatars, counters, site dots, and radius rings use 50% radii.
- Sticky headers use a translucent canvas mix and an 18 px backdrop blur.

These are current patterns rather than a formal numeric token scale. New UI
should reuse the closest existing class or Fluent token.

## 3. Colors

### Core palette

| Purpose | Color | Value |
| --- | --- | --- |
| Brand forest | Forest | `#123f31` |
| Deep navigation | Forest deep | `#092b21` |
| Dark-mode forest | Dark forest | `#102f25` |
| Dark-mode deep forest | Dark forest deep | `#071c15` |
| Primary accent | Lime | `#d6f36b` |
| Light canvas | Pale green-gray | `#edf2ef` |
| Light panel | White | `#ffffff` |
| Light border | Green-gray line | `#d9e2dd` |
| Light muted text | Muted green-gray | `#61736c` |
| Dark canvas | Near-black green | `#0d1814` |
| Dark panel | Deep green surface | `#14231d` |
| Dark border | Dark green-gray line | `#294139` |
| Dark muted text | Pale green-gray | `#9eb1aa` |
| Keyboard focus | Blue focus ring | `#6bb9ff` |

The Fluent brand ramp runs from `#020403` at step 10 through `#f8fffb` at step
160. Important middle values include `#1f6e55` (60), `#268468` (70), `#389b7c`
(80), `#59b093` (90), and `#75c5a8` (100).

### Status and message colors

| Meaning | Text/accent | Background |
| --- | --- | --- |
| Available/success | `#146744` | `#e2f6ea` |
| Warning/temporary state | `#795900` | `#fff3c3` |
| Failed/error | `#9b2938` | `#fbe7e9` |
| Neutral/no data/outside coverage/not entitled | `#52645e` | `#edf1ef` |
| Validation error panel | `#8b2532` with `#b83747` border | `#fcebed` |
| Screening note | `#665100` | `#fff9dc` |
| Processing banner | `#234d68` | `#edf7fd` |

Attention-item vertical markers use `#588f7c` for information, `#d39b17` for
review, and `#b84e5d` for elevated deterministic facts. Some rules, including
the terrain-slope rule, are derived from normalized observations. These levels do not
constitute an overall site risk scale.

## 4. Typography

The application font stack is:

```css
"Segoe UI Variable", "Segoe UI", system-ui, sans-serif
```

The coordinate chip uses `ui-monospace, monospace`. Evidence checksums and
diagnostic values use semantic `code` elements.

### Current type patterns

| Use | Implemented pattern |
| --- | --- |
| Authentication title | 36 px, line-height 1.05, negative letter spacing |
| Hero title | `clamp(34px, 4vw, 52px)`, line-height 0.98 |
| Page/form title | Approximately 26–29 px |
| Section heading | Approximately 20–22 px |
| Navigation | 14 px, weight 600 |
| Body/introduction | Approximately 12–15 px, line-height about 1.5–1.6 |
| Data values | Approximately 15–25 px with stronger weight |
| Labels/metadata | Approximately 8–11 px; important labels use uppercase and letter spacing |

Weights in custom CSS commonly use 500, 600, 650, 700, 750, and 800. Fluent
components retain their Fluent typography unless a surrounding class adjusts
it. Future additions should match a nearby component instead of introducing an
unrelated heading scale.

## 5. Spacing and Layout

### Application shell

- Desktop uses a fixed 244 px left rail and a flexible workspace.
- The rail has 24 px top padding and 15 px horizontal padding.
- The sticky top bar is at least 70 px high with 34 px horizontal padding.
- Main content uses 28 px top/34 px side/45 px bottom padding and centers within
  page-specific maximum widths.

### Common content patterns

- Card gaps are commonly 8–18 px.
- Card padding is generally 14–30 px, with 42–48 px reserved for hero/auth
  content.
- Form fields and report observations use CSS Grid for predictable alignment.
- Projects use responsive `auto-fit` cards with a 260 px minimum.
- Observation cards use `auto-fit` with a 210 px minimum.
- The report workspace uses a map/main column and an insight column, with a
  minimum usable report height around 670 px on desktop.
- New Report uses a 400–470 px form column and a flexible sticky map.

Use existing layout classes and `minmax(0, 1fr)` patterns so long text and map
content do not overflow grid tracks.

## 6. Components

### Navigation and shell

- `Shell` supplies the brand, five primary routes, plan summary, user profile,
  sticky workspace header, offline indicator, and theme toggle.
- Active navigation uses the lime background plus readable dark text.

### Buttons and links

- Fluent `Button` is the standard interactive control.
- Primary actions use Fluent `appearance="primary"` or the lime `.primary-link`
  pattern.
- Secondary and subtle actions use Fluent/default/subtle buttons or
  `.secondary-link`.
- Icon-only buttons require accessible labels.

### Forms

- Fluent `Field`, `Input`, `Select`, `ProgressBar`, `Spinner`, and `Button` are
  used for normal forms and progress.
- Coordinate input is a two-column grid on larger layouts.
- Radius choices use five selectable buttons with a distinct selected state.
- Validation errors use `.form-error` and `role="alert"` where immediate
  announcement is appropriate.
- Destructive project/account actions currently use browser confirmation
  prompts; no custom dialog system is implemented.

### Cards and data displays

- Content panels, project cards, summary/attention cards, module views, evidence
  views, account cards, and pricing/settings panels share the panel/border/radius
  language.
- Observation cards display label, value/unit, temporal/distance metadata, and
  precision notes.
- Evidence cards display provider, dates, dataset/schema version, coverage,
  checksum, disclaimer, allowlisted source link, and artifact preview.

### Status and feedback

- `StatusBadge` combines an icon, text, and success/warning/error/neutral style.
- Loading uses Fluent spinners or shimmering skeleton rows.
- Processing, screening, warning, empty, offline, and update states each use a
  dedicated pattern.
- The service-worker update toast requires the user to choose Update or Later;
  active work is not silently reloaded.

### Map components

- `MapPanel` supports interactive Azure Maps, a static offline map, and a
  coordinate fallback.
- Map controls include layers, radius, opacity/legend information, selected site
  marker, screening ring, source geometry, and configuration messages.
- Map layers are contextual and do not override the report evidence.

## 7. Responsive Design

### At or below 1120 px

- The 244 px rail collapses to an 84 px icon rail.
- Brand text, plan tile, and profile text are hidden.
- Hero, New Report, report, insight, and pricing grids reduce their column width
  or stack where required.
- The report map and insight content move to a one-column report grid, while the
  two insight cards can sit side by side.

### At or below 780 px

- The side rail becomes a fixed 64 px bottom navigation with five equal items.
- The workspace reserves 68 px at the bottom.
- Header and main padding reduce.
- Hero imagery is hidden and content becomes one column.
- New Report reverses into a vertical form/map flow with a 390 px map.
- Report header/actions and map/insight panels stack.
- Metrics, source principles, account, exports, pricing, and evidence layouts
  become single column where specified.
- The update prompt moves above bottom navigation.

The application has a 320 px minimum body width. New interfaces must be checked
at both breakpoints and at 200% browser zoom.

## 8. Icons and Assets

- Icons come from `@fluentui/react-icons` and should be marked decorative when
  adjacent text already supplies the name.
- The PWA identity uses `apps/web/public/icons/icon.svg` plus generated 192 px
  and 512 px PNG variants.
- The PWA manifest uses the PNG assets as `any maskable` icons and reuses them
  for New Report and Projects shortcuts.
- The current Projects hero is generated by React elements and CSS contours.
- `apps/web/public/favicon.svg` is still the default Vite favicon even though
  `index.html` and the PWA build include it. It does not match the PWA icons.
- Source/evidence images are runtime artifacts with descriptive alternative text
  and checksum/version captions, not branding assets.

## 9. Verified Design Inconsistencies

The following source-level issues are documented rather than silently described
as intended design:

- The Projects hero displays “6 authoritative data modules,” but the canonical
  catalog contains 15 modules.
- `index.css` uses `--panel-alt`, `--focus`, and `--text` without defining them
  in either root theme.
- The report UI labels its attention list “SOURCE-NATIVE RULES,” although the
  terrain rule is derived from sampled elevations.
- The favicon is a Vite asset rather than the Civil Site Intelligence mark.

These issues require application edits in a separate task; this documentation
audit does not change application source.

## 10. Animation

- Navigation background/color changes transition over 0.18 seconds.
- The primary link lifts by 1 px on hover.
- Skeleton loading uses a 1.3-second horizontal shimmer.
- Backdrop blur and static transforms create depth in headers, hero imagery,
  map captions, and cards; there is no page-transition framework.
- Under `prefers-reduced-motion: reduce`, animation and transition durations are
  reduced to 0.01 ms and smooth scrolling is disabled.

## 11. Design Rules for Future Development

1. Use Fluent UI controls and the existing green/lime theme before creating a
   custom control.
2. Reuse existing layout, card, status, evidence, warning, and empty-state
   classes before adding a variant.
3. Keep source status visible with text and icon. Never use color alone or red
   danger styling for missing/out-of-coverage information.
4. Preserve evidence hierarchy: observation, source metadata, warning, and
   disclaimer must stay understandable at normal size and 200% zoom.
5. Test light, dark, forced-colors, keyboard focus, reduced motion, 1120 px, and
   780 px behavior for every material UI addition.
6. Keep map layers optional and contextual. The report must remain usable when
   Azure Maps or a live source is unavailable.
7. Use plain language for actions and errors; do not present public data as an
   engineering or regulatory conclusion.
8. Add design tokens or a reusable component only when more than one real use
   justifies it. Do not introduce a competing CSS or component system.

## Related Documentation

- [Documentation Index](../README.md)
- [Product Requirements](../product/requirements.md)
- [Architecture](architecture.md)
- [Development Rules](development-rules.md)
- [Development Phases](../product/development-phases.md)
- [Implementation Status](../release/implementation-status.md)
- [AI Agent Instructions](../../AGENTS.md)
- [Product Feature Guide](../product/features.md)
