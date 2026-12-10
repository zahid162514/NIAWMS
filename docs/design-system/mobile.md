# Revision 5 / U16 — Mobile workflow optimization

26 November 2026. Source implementation; standalone browser fixture passed; compiled MVC and physical-device acceptance pending.

- Warehouse operators and managers now get Home, Issue, Handover and More in the mobile bar. General equipment lookup remains in the permission-aware header; other roles retain existing destinations. Existing authorization remains authoritative.
- Phones use document scrolling rather than an independent nested workspace scroll container. The bottom bar sticks to the viewport in portrait and becomes normal-flow in short viewports (480px or less). Safe-area gutters and scroll clearance reduce obstruction. No scroll lock, automatic submission or forced focus is introduced.
- Primary and secondary form actions stack in DOM order; native form controls keep 16px input text and 48px minimum action targets. Short screens retain ordinary document scrolling. Compact 320–360px layout, responsive form gaps and single-column custody steps improve readability.
- All existing directory scroll regions plus the dashboard stock table gain optional left/right scrolling controls when overflowing. Controls are named per region, respect boundaries, restore focus if resize removes overflow, and do not submit forms. Native table semantics, swipe, keyboard scrolling and no-JS fallback remain intact. Existing columns and data are unchanged. Print hides the new controls.
- Asset, custody and maintenance tag inputs offer capitalization, spellcheck and search-key hints. Camera preview fits the available width and short viewport without cropping its displayed aspect. Browser camera support remains conditional.
- No changes to controllers, application services, persistence, production dependencies or database schema. No seed data. Virtual keyboard behavior, notch safe areas, actual camera scanning, screen readers and MVC rendering still require physical/runtime acceptance. The browser fixture inlines real CSS and JS and uses fallback font rendering; it is not an application screenshot or a full accessibility audit.

Next: U17 global validation, transactional states and recovery. Evidence: U16 (historical reference excluded).
