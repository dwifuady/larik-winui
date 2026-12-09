# Feature detail and known gaps

The README keeps the short version. This file is the long one: what each surface does today, and
what it deliberately does not do yet. Update it when behaviour changes, and keep the two in sync.

## What works

### Editions

- **Microsoft Store** — SQL Server and PostgreSQL built in, Microsoft-signed, no Drivers page and no
  downloaded assemblies.
- **GitHub** — the same core plus Settings → Drivers and the curated index (MongoDB today).

- **Self-update (GitHub edition)**: the unpackaged installer and portable ZIP check GitHub Releases
  once at launch, show a non-blocking notice, download in the background, verify the published
  `SHA256SUMS.txt`, and install. Verification fails closed: a release without a checksum asset, an
  unreachable checksum, a missing entry or a mismatch blocks the install, and asset URLs must point
  at a GitHub download host. An installed copy runs the per-user installer silently and reopens
  Larik; a portable copy replaces its own folder after the app exits. Settings → About → **Check
  now** runs the same check on demand and remembers **Check for updates automatically** in
  `app_state`. A packaged build (the Store edition, or a debug run through `winapp`) never checks
  or replaces its files: About hides the updater and says Store updates come from the Store.

- **AI agents (MCP)**: `Larik.Mcp.exe` is an MCP server that agents such as Claude Code, Cursor,
  VS Code and Codex launch over **stdio** — no port, no token, no listener. It reads the same local
  store and Windows Credential Manager entries as the app, so an agent uses saved connections without
  ever seeing credentials. Exposure is opt-in twice: a global switch (default off) plus a per-workspace
  level — **Off**, **Read only** or **Read and write** — and unknown values read as Off. **Four tools**:
  `list_connections`, `list_databases`, `get_schema` (typed columns, primary keys, foreign keys,
  optional routines), `run_query` (200 rows by default, 1000 max, per-set `truncated` flag, engine
  messages, plus the agent's `description` and ticket `reference`) and `open_in_studio` (drops the
  agent's statement into a query tab in the right workspace and switches there — nothing runs). Read-only workspaces are enforced in two layers: the provider's fail-closed statement
  classifier, and the engine itself — SQL Server runs every read-mode batch in a transaction that is
  always rolled back, PostgreSQL in `BEGIN TRANSACTION READ ONLY`. A statement the classifier cannot
  prove is a read is refused with the reason and the two ways forward. Every call, including refusals,
  is audited in `mcp_log` in the same SQLite store. Reads and schema work with the studio closed.
  Deliberate gap: write workspaces are approved **inside the studio**, so with Larik closed a write is
  refused rather than run on the saved login's permissions — client-side elicitation is blocked by the
  SDK's tool pipeline (see the gap table). Exposure, onboarding and the activity list live in
  **Settings → AI agents**: the switch, one level per workspace (Off / Read only / Read and write), a
  copy-paste command for Claude Code, Cursor, VS Code and Codex, and a live list of calls including
  refusals. A shipped build installs `Larik.Mcp.exe` beside the app and aliases it as **`larik-mcp`**.

  **Writes ask first.** On a Read and write workspace every `run_query` parks on a dialog showing the
  agent's reason and reference above the statement — Deny is the default button, so Enter on a prompt
  nobody read runs nothing. A call with no `description` is refused before the prompt appears, because
  "run this" is not something a person can judge. When
  the window is not in front, a Windows notification and a taskbar flash bring it back; the notification
  carries **Run it** and **Deny** buttons, so a decision can be made from the notification centre
  without finding the window. Two minutes without an answer refuses and the agent gets the reason.
  The agent's call stays blocked the whole time, and the audit row records who decided.

  **One studio per session.** Windows starts a fresh process for every activation — a shortcut, and
  also a click on an approval notification — so the app registers a single-instance key: later
  activations are redirected to the running studio, which comes to the front instead of a second
  window, store and approval channel appearing.

  **Limits that protect the agent as much as the server.** A statement is stopped after two minutes
  whatever the workspace's own timeout says (a saved profile can wait forever; an agent cannot), with
  a message that suggests narrowing the query. Results are trimmed by dropping rows until they fit
  one MiB — columns, leading rows and the `truncated` flag survive, so the agent still learns
  something. At most two calls run against one workspace at once. Clearing the activity list asks
  first, because it is the only record of what an agent did.

- **Vertical tabs, groups and pinned folders** per workspace, active tab tinted with the workspace
  colour (2 px strip + 26 % tint), database subtitle revealed on hover/active, close button.
  **Groups** are collapsible headers with a colour edge and a count; their tabs indent underneath,
  and a group lives in the same band as its members. **A pinned group is a folder** in the section
  above the TABS header (stacked colour mark, name, count; expands in place at the compact 36 px
  pinned height). **Group by database** is a one-shot action in the TABS header, shown only when two
  loose tabs share a database; it reports *Grouped n tabs* with an **Undo** in the status bar, and a
  new tab opened on that database then joins its group. Right-click a tab for **Move to group**,
  **New group from tab**, pin/unpin (a grouped tab pins its group) and close; right-click a header
  to rename, collapse, pin (the folder form) or ungroup. **Drag a tab to reorder it** within its
  band; dragging it across a header moves it into that group. Unpinning a group returns its tabs to
  the TABS band as loose tabs. Pinned tabs themselves are more compact (36 px); unpinning returns the
  tab to the normal rail. The order and group membership survive a restart and a workspace switch.
  **Double-click a tab title** (or right-click → Rename) to rename it
  **inline**; Enter commits, Esc cancels, clicking away commits. **Middle-click a tab to close it**
  (the same path as its close button and context menu, so an open transaction still asks first).
  Closing is non-destructive: the tab
  **moves to the archive** and can be restored into its group.
  **New tabs open at the top of the unpinned section**, and the **New tab row** is a full-width
  tab-like row above them (Arc-style) rather than a small + in the header. Ctrl+T works too, and
  **Ctrl+Tab / Ctrl+Shift+Tab** cycle the active workspace's query tabs from anywhere in the app
  (wrapping at the ends, never leaving the workspace).
  The workspace switcher spans the full rail width; the sidebar toggle lives in the title bar
  (Ctrl+B also works). While the rail is hidden, hovering the left edge of the window pauses
  briefly (so an accidental graze does not flash it) and then floats the rail in as an
  all-corners-rounded Acrylic overlay below the title bar without shifting the editor; moving back
  into the content dismisses it, while open flyouts, inline renames and drag reorders hold it in
  place. The connection state sits on one line under the workspace name with its
  single action (**Connect** / **Disconnect**) at the end of that line, so the primary action is
  beside the workspace it opens instead of in the status bar. Once connected that line also names
  the login (or **Windows authentication**); while disconnected it omits the login and keeps the
  provider instead. The database row only appears once a
  connection exists, and the toolbar badge repeats the database only while the rail is collapsed —
  it opens the same workspace panel, so connecting and switching stay reachable with the rail shut.
  The picker puts databases the login can open first, then the rest alphabetically.
- **Pop-out tab windows** (parity with the Tauri app): **Ctrl+Alt+O** or a tab's context menu
  **Pop out window** moves that tab's editor and results into its own always-on-top window, sized
  and positioned over the shell. The rail keeps the row (marked with a window glyph) and the
  selection; the content area shows *This tab is open in its own window* with **Show window** and
  **Dock back**. The window carries Run/Stop, Format, a pin toggle, **Ctrl+R** to collapse the
  editor so the results fill the window, and **Ctrl+W** (or its close button) to dock the tab back
  with its SQL, results and session intact. It renders the same `TabViewModel` and `QuerySession`
  as the shell, so nothing is copied, `BEGIN TRAN`/temp tables still belong to the tab, and closing
  the tab or its workspace closes the window. The state is not persisted: a restart opens every tab
  docked. Deliberate differences from the Tauri window: result tabs can be selected and closed
  there but renamed/reordered in the shell only, and the editor's undo history starts fresh (the
  surface is rebuilt from the tab's saved SQL, exactly as the Tauri pop-out reloads from storage).
- **New-tab command palette**: the New tab row opens a searchable palette instead of a modal
  database picker. Type to filter the workspace's databases, use Up/Down, and press Enter to open
  the tab (Esc or the backdrop cancels). Databases the login can open lead the list, alphabetically,
  followed by the ones it can only see; the current tab's database stays first in its group. Names the
  login cannot open are listed but **disabled** (labelled *no access*) and are skipped by the arrow
  keys, Enter and clicks. With no databases available, Enter opens an unbound tab.
- **History**: one page with two halves. **Runs** lists every execution — yours and the agent's —
  newest first and day-grouped, with the statement, database, duration, row count, an actor chip and
  the outcome (ok, failed, refused or cancelled). A row opens the tab the run came from, or the same
  SQL in a new tab when that tab is gone — never both, so history cannot litter the rail. Runs is
  scoped to the active workspace with a workspace menu to widen it to all of them; the search box
  matches statement, workspace and database, and All/You/Agent/Failed narrows by actor or outcome.
  Statement text is kept on a **30 / 90 / 120-day** window chosen on the page itself, pruned by the
  hourly sweep and at launch. A statement the `WHERE` guard refuses is recorded too: the log is the
  evidence that the guard held. Ctrl+Shift+H opens the page; the TABS header's archive button opens
  it on the other half.
- **Archive & history**: the TABS header's archive button opens the page on **Archived**, listing
  archived tabs with their workspace, database, saved SQL preview and age — across every workspace,
  because the sweep can archive a tab you are not looking at. Restore puts the tab
  back in its workspace (pin state, and its group when that group still exists); Delete or
  **Clear all** removes history.
  Inactivity is tracked per tab (last selected or edited). **Auto-archive** is configurable on that
  page — a toggle plus *n* days (default 30) and **Run now** — and an hourly sweep archives tabs
  untouched for *n* days. Pinned tabs, the tab currently in view, and the last tab of a workspace
  are never auto-archived. Archive state and the setting live in the same SQLite database as the
  session.
- **Workspaces, connections and databases**: a first run opens an empty **welcome surface** with one
  action — **New workspace** — instead of shipping sample data. The rail stays hidden until the first
  workspace exists, then opens automatically; deleting the last workspace hides it again and returns
  to the welcome surface. One space owns exactly one connection; that
  connection exposes several databases. Each query tab opens its own persistent **session** from
  that connection, so a transaction, temp table or `SET` option in one tab never leaks into another
  tab (the same model as SSMS, DBeaver and DataGrip). The rail's top strip carries the workspace
  switcher, whose chip shows the workspace name; the line beneath carries the connection state (dot
  **and** `Connected`/`Disconnected`) and the one action for it, so **spaces start disconnected**
  and the way to connect is beside the workspace rather than in the status bar. Running a query
  while disconnected asks whether to connect first, with **Connect** as the primary action and
  **Not now** leaving the tab untouched instead of writing a failed result; connecting from that
  prompt runs the pending query. While a statement runs, a **Running…**
  pill with a progress ring sits in the toolbar (beside Stop) and a full-width indeterminate bar
  under the toolbar keeps the state visible even when the editor has focus. The database row under it is a picker for
  the active tab, filled from the provider once connected, and it is absent while disconnected
  instead of showing a dead "not connected" control. Switching
  database updates that tab (and the space while it is active): the rail, toolbar badge, status bar,
  tab subtitle, snippet dialect and completion schema all follow. A `USE <database>` executed in a
  tab is adopted the same way: after the batch the provider reports the session's database and the
  tab, rail, picker and completion schema re-point at it, so the next run is not switched back.
  Other tabs keep their own database
  and schema.
  **Connection security follows the server, not the workspace.** SQL Server starts with **Trust
  server certificate** off, so a remote server's certificate is verified; local targets (`localhost`,
  `.`, `(local)`, `(localdb)\…`, loopback) skip the check automatically. PostgreSQL resolves an empty
  **SSL mode** to `VerifyFull` for remote hosts and `Prefer` for localhost, and an explicit value
  always wins. Older saved profiles keep the value they were saved with, so re-open a remote
  workspace's advanced settings once after upgrading if it was created before these defaults.
  An unverified remote profile is marked **UNVERIFIED** in the workspace list, with the full warning
  in its tooltip, and the connection form shows the same sentence while you edit it.
  **Expired password reset at sign-in.** When a SQL Server SQL-authentication login fails to connect
  because its password has expired (`18487`) or must be changed (`18488`), Larik prompts in place
  for a new password — matching SSMS's login-packet reset (`SqlConnection.ChangePassword`) without
  requiring an open session or admin intervention. Policy rejections (`18462`–`18468`, `15114`–`15120`)
  stay inside the prompt so you can adjust the password; once accepted, the new password replaces
  the expired secret in Windows Credential Manager and the workspace retries connecting once. If you
  cancel the prompt, the rail reports **Password expired** / **Password must be changed** with a
  direct **Change password** action; clicking **Test** in Workspace settings also expands an inline
  password-change card when the test hits an expired password. Windows authentication profiles never
  offer the prompt.
  An Arc-style row of **workspace icons** at the bottom of the
  rail shows at most three visible workspaces, the current one tinted in its colour; clicking an
  icon switches workspace. Past three the row is a window that follows the active workspace and
  grows a chevron only on a side that still has one, so it steps to the neighbour instead of
  shrinking into unlabelled specks; the labelled workspace list stays one click away in the rail
  header.
  Every row in that list carries a quiet **provider chip** (`SQL Server`, `PostgreSQL`, `Demo (in-memory)`) from
  the provider's own display name, so two look-alike workspace names are distinguishable without
  opening either. The switcher no longer edits: it only switches, offers **New workspace**, and
  points to **Manage workspaces…**.
  Each workspace wears a curated Fluent icon and falls back to the first letter of its name, so no
  workspace is ever a blank; the icon is picked beside the name in the workspace dialog, and the
  colour swatch next to it opens the palette in a flyout. Choosing a colour closes the flyout and
  re-tints the icon, so the header stays one compact identity row and the connection form keeps the
  height. The active
  workspace gets a tinted chip instead of the old ring — a ring only reads as a dot — and colour is
  now a state signal (active workspace, tab tint), not the identity.
  **New workspace** opens one dialog for the icon, name, colour and connection (rare provider fields
  open from an **Advanced connection settings** row, so the form keeps its shape); nothing is created
  until **Create & connect**, so Cancel leaves the workspace list untouched. Each workspace owns a
  palette colour (icon chip, tab strip/tint and Run button). A provider that opens a local file
  (SQLite-style) gets an editable path field with a **Browse…** action beside it; the picker only
  opens existing files, so a new database is still created by typing its path.
  **Manage workspaces…** opens a dedicated **Workspaces page**: one ordered list with each
  workspace's provider, endpoint and configured identity (for example
  `PostgreSQL · db.internal:5433 · readonly_analyst`, or
  `SQL Server · (localdb)\MSSQLLocalDB · Windows authentication`). The identity comes from the
  provider's additive `DescribeIdentity` member, so the shell never assumes a `user` field. Rows drag
  to reorder the switcher and rail footer, and the order is the same `sort_order` the store already
  writes. **Hide** takes a workspace out of the rail and switcher without touching its tabs,
  sessions, connection or place in the order; **Show** returns it there. Hiding the open workspace
  takes effect in the rail after you switch away, so the current context never vanishes. **Edit**
  opens the workspace settings dialog from the list; switching stays in the rail and switcher.
  **Workspace settings**: icon, name, colour and the connection
  in one form (a workspace *is* its connection). Saving rebuilds the connection only when it actually
  changed — renaming never drops a live session — and a workspace you are not in stays disconnected
  instead of changing what is on screen.
  **Workspace settings ends with a divided danger section**: quiet red **Delete workspace**, one line
  stating the consequence, and a second confirmation. The profile and its stored secrets are removed,
  but every tab that holds SQL moves to **Archive** first, so deleting a workspace never discards the
  user's work.
  The database flyout is only about databases. Switching — from the top dropdown, the
  icons, or a two-finger horizontal trackpad swipe over the rail — slides the query content in from
  the side the new workspace lives on (left/right matches the icon order), and is skipped when
  Windows animations are turned off. A swipe moves one visible workspace per gesture and does not
  wrap at the ends.
- **Schema browser**: `Ctrl+K` (or the browse button beside the database row) opens a **peek**: one
  search field over tables, views, procedures and columns, recents first, grouped by schema, with the
  highlighted object's detail in a pane. Tables and views show their columns with types and PK/FK
  badges; procedures show their parameters and are inserted as a full `EXEC` call (never previewed).
  Enter inserts the dialect-quoted name at the caret (`[dbo].[Orders]`), Shift+Enter previews the top
  100 rows into a new result tab and reveals the pane if it was hidden, Up/Down move, Esc returns
  to the editor. The **pin** button docks
  the same surface as a 300 px inspector beside the editor (columns and parameters expand under the
  selected object); the pin unpins it. Recents are kept per workspace for the session and only track
  tables/views, and the popup never replaces the tab rail.
- **Real execution**: connect opens the provider connection and the grid renders returned
  columns/rows (NULLs dimmed, numerics right-aligned). Errors come back from the provider with
  timing. **Ctrl+Enter runs only the statement under the caret** and leaves it selected, so the
  run is visible and a second F5 repeats exactly that statement; **F5 runs the whole document**
  (or just the selection when text is selected) and splits `GO` into real server batches, because
  the driver (unlike SSMS/sqlcmd) does not understand `GO`. The toolbar Run button follows
  Ctrl+Enter, and Ctrl+\ runs the current statement into a new result tab. Run state is per tab:
  the toolbar disables Run and shows **Stop**, which cancels the command without closing the
  session. The active provider's editor language owns tokenizing and boundaries; T-SQL understands
  strings, quoted identifiers, line/block comments and `GO` separators (including indented `GO`),
  and PostgreSQL understands dollar-quoted bodies, `E'...'` escape strings, `"quoted"` identifiers
  and nested block comments.
- **PostgreSQL**: choose it in the workspace dialog like any provider. Each tab opens one physical
  backend per database (PostgreSQL cannot switch database on a live connection), so switching the
  tab's database selects the matching backend while transactions and temp tables stay on it.
  `Ctrl+K` lists tables, views, routines and columns from `pg_class`/`information_schema`, completion
  inserts `"public"."orders" AS o`, `CALL` expands a procedure with positional `NULL`s, previews and
  foreign-key lookups use `LIMIT`, `RAISE NOTICE`/`WARNING` open a Messages tab, and the `TXN` guard
  follows the `BEGIN`/`COMMIT`/`ROLLBACK` the tab issued (a failed statement inside a transaction
  marks it rollback-only).
- **MongoDB (add-on)**: install the driver from Settings → Drivers (or the workspace dialog) and pick
  it like any provider. Paste an Atlas `mongodb+srv://` URI into **Connection string** (kept in
  Credential Manager) for a cluster, or use Host/User/Password for a direct `mongod`. The editor is your
  T-SQL — statements are translated into aggregation pipelines or write commands, the pipeline that ran
  is shown in a collapsible *Generated query* strip, sampled collections act as tables, `USE [db]`
  switches the tab's database, and a `db.collection.method(…)` mongosh subset passes through.
  `BEGIN TRAN` reports "not supported yet". A workspace exposed to an agent as **Read only** runs
  reads through the provider's `IReadOnlyStatementPolicy` (add-on 1.2.0 and later); writes and mixed
  batches are refused there. Supported syntax, settings and the deliberate limits live in
  the add-on's repository (`dwifuady/larik-mongodb`).
- **Server messages**: `PRINT`, `RAISERROR` up to severity 10, `SET STATISTICS IO/TIME`, optimizer
  warnings and `USE`'s *Changed database context* arrive through the provider's message channel and
  open a **Messages** tab beside the result tabs, as selectable monospace text. One Messages tab per
  batch keeps attribution honest (messages can arrive between result sets); errors keep their own
  result tab, and the status bar reports the message count.
- **Transactions, visibly**: because each tab owns a session, `BEGIN TRAN` / `COMMIT` /
  `ROLLBACK` behave per tab. After every run the app asks the provider for the session's
  transaction state (`@@TRANCOUNT`/`XACT_STATE()` on SQL Server; PostgreSQL has no nested
  transactions, so the provider tracks `BEGIN`/`COMMIT`/`ROLLBACK` and marks a failed statement's
  transaction rollback-only) and shows a `TXN` badge on the tab plus a status-bar guard
  ("1 open transaction") with **Commit** and **Roll back**. Switching tabs switches the guard;
  closing a tab rolls its transaction back;
  disconnecting, changing the connection or switching database is refused while a transaction is
  open. Like SSMS, the app stays in autocommit and does not wrap a run in a transaction
  or expose a DBeaver-style autocommit switch. Isolation remains the server default;
  `SET TRANSACTION ISOLATION LEVEL ...` works, and now only affects the tab that issued it.
- **Snippet completion**: type a trigger prefix, get a popup anchored to the caret via
  `ITextSelection.GetRect` (text-area coordinates, offset by the editor's padding), Up/Down to move,
  **Tab or Enter accepts**, Esc dismisses, and **Ctrl+Space** asks for the list on demand (it never
  types a space). Space is never intercepted: it types a space, so column
  lists can be typed through and a column is inserted one at a time with Tab/Enter.
  Expansion honours `${cursor}`, `${1:default}` (prefills text and leaves the first marker
  selected so typing replaces it; markers are independent defaults, not linked tab stops),
  `${paste}` (clipboard text, read when the snippet is accepted), and
  `alias.`/`table.` column completion resolved through the
  statement's aliases. Right-clicking a selection offers **Add to snippet…**, which saves it with a
  suggested trigger and name; the rest of the context menu keeps undo/redo, cut, copy, paste and
  select all. Completion is clause-aware: after `FROM`/`JOIN`/`INTO`/`UPDATE`/`TABLE` it
  lists every table in the active database with its schema, and inserts a runnable name in the
  dialect's quoting — `[dbo].[Promotion] AS [p]` on SQL Server (plus a `no alias` variant); typing a
  schema (`FROM dbo.`) narrows the list and is not repeated in the insert. After
  `SELECT`/`WHERE`/`ON`/`AND`/... it lists the
  statement's columns through their aliases (`[c].[full_name]` on SQL Server, bare
  `c.full_name` when the provider has no quoting) — every inserted identifier is quoted the
  dialect's way, so a field named `Key` arrives as `[Key]` instead of breaking the statement — scoped
  to the tables of the statement,
  even when the FROM clause sits below the caret, which is how `SELECT t.` lists only `t`'s table —
  suggests join conditions after `ON` only (not after `WHERE`), offers the clause continuations
  (`GROUP BY`, `HAVING`, `ORDER BY`, `UNION`, `OPTION`) after a predicate, and the
  built-in functions (`COUNT()`, caret inside); after `UPDATE x SET` and `INSERT INTO x (` only that
  table's columns are offered (with ` = ` for SET); `DECLARE`d `@variables`, `USE` databases and
  CTEs complete too — a CTE takes its columns from an explicit list, its SELECT aliases, or the
  source table when it selects `*`, and shadows a real table of the same name. Views complete exactly
  like tables (their detail says `view`), and after `EXEC`/`EXECUTE` (`CALL` for engines that use it)
  procedures are offered with their parameters: accepting one inserts the whole call
  (`EXEC [dbo].[find_user] @id = NULL, @name = NULL`) and leaves the first `NULL` selected, so the
  signature is visible instead of memorised. Elsewhere it mixes
  snippets, keywords and schema. Ranking follows what was typed: a keyword or table that *starts*
  with the word beats a snippet that merely contains it (`wher` leads with `WHERE`, not the `selw`
  snippet), and keyword matches keep the dialect's declared order instead of sorting alphabetically.
- **Snippet manager (Settings)**: the gear in the query toolbar opens a Settings page with a
  **Snippets** section modelled on the desktop app's `SnippetsDialog`: search and category filters,
  a built-in/custom badge, and an editor for the trigger, name, category, description and expansion
  content. Built-ins can be edited, disabled and reset to their catalog default but not deleted;
  custom snippets can be created and deleted. Each snippet can be scoped to **All SQL databases**,
  **SQL Server** or **PostgreSQL**, and typing the trigger then Tab expands it in the editor. Rows
  persist in the same SQLite database as the workspace (the `snippets` table, same shape as
  `src-tauri/src/storage/snippets.rs`), with built-ins seeded by stable id so edits survive upgrades.
- **Persistence**: a SQLite database at `%LOCALAPPDATA%\Larik WinUI\larik-winui.db` for the unpackaged
  build, or `<package>\LocalState\larik-winui.db` for a packaged (MSIX) one
  (`larik-winui-dev.db` in Debug builds) keeps `spaces`, `space_settings`, `tabs`, `archived_tabs`,
  `snippets` and `app_state` — the same model as `src-tauri/src/storage`, extended with pin state,
  the inactivity clock and archived tabs — so spaces, connection profiles (non-secret settings),
  tabs, their SQL, pins, archive history and snippet edits survive a restart, as does the **window
  rectangle** (stored under `app_state` as DIPs, never the maximized size) and the **results-pane
  height / cell-preview width**, so the next launch opens where you left it. Workspace order and
  the **hidden-from-rail** flag also survive. WAL mode, foreign keys
  with cascade deletes, schema versioned via `PRAGMA user_version` (v2 adds the tab and archive
  columns/tables in place; v3 adds the workspace icon; v4 adds the rail visibility flag; v5 adds
  tab groups; v6 adds custom reference metadata; v7 adds the MCP exposure level and the audit and
  approval tables; v8 adds the run log; v9 adds the agent's reason and ticket reference); a
  pre-SQLite `studio.json` is imported once. The **run log** (`run_log`) records each execution —
  studio or agent, statement text, duration, rows, status and the workspace it ran in, plus the
  agent's reason and ticket reference when it gave one — so it is
  pruned to a **30 / 90 / 120-day** window instead of kept forever, and a workspace can record
  nothing at all (`record_runs` in `space_settings`). Spaces still start
  disconnected. Provider-declared password fields are kept in Windows Credential Manager (never in
  SQLite), so SQL-auth connections reconnect after a restart without re-entering the password.
  Corrupt state opens the welcome surface instead of failing the launch. The store is deliberately **separate from the Tauri
  app's** (`%APPDATA%\larik\larik-sql-studio\data\larik.db`): the two schemas share table names but
  not versions, so the WinUI build keeps its own file and the two apps install and run side by side.
  The first launch after this split copies the WinUI build's older `%LOCALAPPDATA%\Larik` database
  (and `studio.json`) forward once, without touching the Tauri store. A packaged (MSIX) build keeps
  its state in the package's `LocalState` instead — `LarikPaths` asks
  `ApplicationData.Current.LocalFolder` when the process has package identity, so an uninstall takes
  the data with it and the Store and GitHub editions never share a database. Packaged builds do not
  import the old `%LOCALAPPDATA%\Larik` store; that carry-over belongs to the unpackaged edition.
- **Diagnostics log**: every launch writes one local log file beside the state database
  (`logs\larik-<date>-<time>-<pid>.log`) and Settings → About shows the folder with an **Open
  folder** button. The log records version, OS, loaded providers and add-on load errors, query and
  cell-preview breadcrumbs (lengths, row counts, timings) and full exception stacks for unhandled
  UI-thread, app-domain and task exceptions. It stays on the machine and never includes SQL text,
  cell values or credentials. A marker detects a previous session that crashed or was killed; ten
  sessions are kept, for at most 14 days, and a session that grows past 4 MB continues in a new
  file, so retention is automatic and nothing needs deleting. This is the file to attach to a bug
  report.
- **Result tabs and grid**: results start collapsed so the editor owns the window; the first run
  reveals the pane with a short slide from below, at the height you last dragged. **Ctrl+R** toggles
  the pane, and running a query while it is hidden opens it again. Closing the only result hides the
  pane again; a single result's header carries its own close button (multiple results close from
  their tab strip). A batch (or a
  statement returning several result sets) opens one result tab per result, DBeaver-style.
  Ctrl+Enter replaces the active result tab; Ctrl+\ appends new
  result tabs. Tabs show their row count or error, can be switched and closed, and belong to their
  query tab. **Drag a result tab to reorder it** within the query tab; the active result stays
  active and each tab keeps its name (names are assigned once, not from the position).
  **Double-click a result tab to rename it** in place; Enter commits and Esc cancels. Each grid is
  virtualized — a `ListView` realizes only
  the visible rows and recycles
  their containers, so a 1,000-row result stays quick and light to switch back to. A real grid with
  header/row/column rules and a sticky header. **Middle-click inside the rows to autoscroll**: a
  pan puck appears at the press point and the grid then scrolls vertically and horizontally with the
  pointer's distance from it, without holding the button; the sticky header and row-number gutter
  follow, and a click, Esc, the wheel or any typing ends the mode (that ending click is swallowed,
  as Windows does). A sticky **row-number gutter** stays put while the
  columns scroll vertically with the rows and narrows to the digit count; clicking a number selects
  the whole row (Shift extends the row range), and a right-click inside a selected block keeps that
  block without requiring Shift. Click a cell or move with the arrow keys; Shift
  extends the selection; Ctrl+Space selects a column; Ctrl+A selects everything. **Space** opens a
  **cell preview** beside the grid with the full, untruncated value, the column type and row
  number, explicit NULL/empty states and a copy button. The grid itself reads at most 2,048
  characters per cell (tooltip 512) so a whole-document cell cannot make scrolling expensive; it
  shows an ellipsis where it cut the text, and the preview always has everything. Arrow keys keep it
  in step with the focused cell; it stays open while switching result or query tabs (showing the
  active cell in the new context, and returning to the cell you left), and Esc or its close button
  turns it off until you open it again. **Shift+Space** opens the foreign-key reference instead: for a
  small lookup table the whole table is shown as a real column/row grid with the matching row
  highlighted; for a large one only the matching rows are fetched (a metadata row estimate chooses)
  and shown as record cards, where a wide row reads better in the narrow pane. A composite key
  filters on the columns present in the result. The link button toggles value/reference for the same
  cell, and the resolver only previews a reference when the source table is unambiguous. A small link
  icon in the column header marks a foreign-key column (tooltip names the target) and opens the same
  preview. Columns without a declared FK can get a **custom reference** from the grid's context menu
  (pick the target table and key column in a draggable picker); it is stored in Larik's local
  database for that workspace and database, never on the server, and a real foreign key still wins.
  JSON and XML values are auto-detected and pretty-printed, an **Auto / JSON / XML / Plain** selector
  overrides the guess (invalid input falls back to the raw text with a note), Copy takes the
  formatted value, and the panel's left edge can be dragged between 240 and 720 px while the grid
  keeps a usable width. JSON and XML are syntax-coloured with the editor's token brushes,
  and **Ctrl+F** opens a find-as-you-type bar over the value with a match count; Enter / Shift+Enter
  (or F3 / Shift+F3) steps matches, and **Esc** closes find before the pane. The query re-runs as the
  focused cell changes, so arrowing down a JSON column keeps the same key highlighted.
  Ctrl+C copies the
  selected range as TSV (spreadsheet-friendly), Ctrl+Shift+C includes column headers, and the
  context menu offers Copy / Copy with headers / **Copy as INSERT** (a SQL `VALUES` list, the whole
  row when a single cell is right-clicked) / **Copy as IN clause** / Select all, formatted as
  provider-typed SQL literals. **Export results…** in the same menu
  writes the whole result (not the selection) through the Windows save picker, where the file type
  *is* the format choice: CSV (RFC 4180, CRLF, header row, NULL as an empty field, UTF-8 with BOM
  so Excel reads non-ASCII, and a leading `'` on values a spreadsheet would otherwise run as a
  formula) or JSON (array of row objects, real `null`s, duplicate column names
  suffixed). The status bar reports the row count and file name. Drag a header edge to resize a column;
  drag the header body to reorder columns (cell values, selection, reference lookups and copy all
  follow the visual order); widths persist with that result set. Each result also remembers its vertical/horizontal scroll
  offset and active cell, so switching to another result or query tab and back returns to the same
  row. The provider caps each result at 5,000 rows (100,000 ceiling) while reading, and a truncated
  result says **Showing first 5,000 rows**. Switching query tabs restores that tab's result tabs;
  running a query while another tab is active writes to the tab that started it.
  **Edit a row in place** when the result proves which row it came from: double-click a cell (or
  press F2) and a compact editor opens over it with Apply/Cancel; the NULL button (or Ctrl+0) writes
  NULL instead of an empty string. A change is *staged*, not written: the cell keeps a tint and a
  dot, a bar under the grid counts the changes, **Ctrl+Z** undoes the last one, **Discard** reverts
  them all, and **Save changes…** shows the exact UPDATE/DELETE statements before anything runs.
  All staged changes save as one batch inside a transaction on that tab's session, and the grid is
  patched in place afterwards (when the engine reports affected rows) so it never jumps to the top.
  Deleting is staged the same way (**Delete** key or the row menu), danger-styled in the review.
  Editing requires a single plain SELECT whose mapped table reports a primary key that the result
  also includes — a join is editable when each table's key is selected, and the select list's
  qualifiers (`[s].[Id]`) are what attribute a column when both tables have that name. Views,
  tables without a key, GROUP BY/DISTINCT/UNION, wildcard projections, computed expressions and
  CTEs stay read-only and the status bar says why; identity, computed and date/time key columns are
  never written. A double-click on a cell that cannot be edited explains itself in one line instead
  of opening a dialog.
- **Find and replace**: Ctrl+F opens a compact bar over the top of the editor (Ctrl+H opens it with
  the replace row revealed); the bar counts matches (`3 of 12`, `No results`) and Enter / Shift+Enter
  or F3 / Shift+F3 walk them with wrap-around. A selection seeds the query, so select a word and
  Ctrl+F to find the next occurrence. Matches are painted with character-background tints; the
  current match is much stronger and underlined, so it stays obvious while the find box holds
  focus and the editor hides its selection. The selection still drives accessibility, and its brush
  follows the theme (including HighContrast). Replace
  and **Replace all** are one undo step each, Esc (or the close button) returns to the text, and
  switching tabs closes the bar because it belongs to the editor, not the document.
- **Syntax highlighting**: the active provider's `IEditorLanguage` classifies keywords, functions,
  strings, numbers, variables and comments live with theme-aware tokens (`StudioSyntax*Brush`,
  HighContrast falls back to the system text colour). The editor tokenizes on a 140 ms debounce so
  typing never waits for a repaint. A **line-number gutter** matches the RichEdit line boxes, sizes
  itself to the line count and scrolls with the document. **Middle-click in the editor to
  autoscroll** the document in both directions with the same pan puck: the mode stays after the
  click is released, the window shows the four-way cursor, and it ends on any click, Esc or a
  keystroke. It is a view gesture, so the caret and selection are left where they were. Character
  formatting is kept out of the undo stack: the surface
  owns text snapshots, so Ctrl+Z/Ctrl+Y still undo typing (and an accepted snippet) rather than
  colours.
- **Notes**: **Ctrl+Alt+N** (or the Notes pane's **+**) attaches a note to the statement under the
  caret, or to an explicit selection. The anchor is the statement range, not a line: inserting or
  deleting lines above rebases it, so the marker and the pane's *Statement 1 · Line 3* follow the
  text. The note is stored with a text fingerprint (the quoted range plus surrounding characters),
  so reopening the app re-finds it even after the file changed. When the anchored text is gone the
  note is **not** deleted or moved silently: it stays in the pane as **Anchor lost** with a
  **Re-anchor** action, and the tab keeps a note badge. A note on a tab with no statement belongs to
  the tab itself. Four kinds (Note / TODO / Decision / Observation) are a label with an icon, never
  a colour-only signal. The right-hand pane lists this tab's notes, every note in the workspace, or
  only the lost ones; selecting a note picks its statement and opens the editor beside it. Editing is
  inline (no modal, no Save button): body and kind save after a short pause, Esc closes, and deletion
  is undoable from the status bar. Notes live in their own `notes` table, survive archiving with the
  tab, and are pruned only when the tab is permanently deleted.
- **Design system**: DESIGN.md tokens, Light/Dark/HighContrast dictionaries, mono editor,
  status bar with the transient message + `Ln/Col` (connection state lives in the rail),
  splitter between editor and results. **Settings** (appearance, snippets, about) and the
  **Workspaces** manager are app destinations: Workspaces opens from the switcher, while Settings
  sits on its gear in the rail footer beside the workspace dots - the query toolbar only carries
  editor actions (Format, Run, Stop). Appearance offers **Use Windows setting / Light / Dark**;
  the choice is saved in `app_state` (`theme`), applied before the first frame, and runtime
  switches move the content, result rows, editor syntax colours, code-built flyouts (the workspace
  switcher and connection dialogs included), caption buttons and Mica together without a restart.
- **Editor seam**: the shell never touches a `RichEditBox`. It drives `IEditorSurface`
  (text, caret, `EditorLanguage`, `CompletionSource`, `TextChanged`/`CaretChanged`/`CommandRequested`,
  `FocusEditor`), so the editor can be swapped for a WebView2/Monaco island without changing the
  rail, tabs, spaces, toolbar or results. `Services/StudioCompletionSource.cs` bridges snippets +
  schema + the active dialect into whichever surface is mounted.
- **Native chrome**: the window uses a `MicaBackdrop`; the rail, toolbar and status bar are
  transparent so they read as one chrome surface with the title bar, and only real content sits on
  Fluent card brushes (`CardBackgroundFillColorDefaultBrush`). Falls back to the design's solid
  background when `MicaController.IsSupported()` is false. A forced Light/Dark choice recreates the
  backdrop so Mica matches the content instead of the OS, and `AppWindowTitleBar.PreferredTheme`
  keeps the caption buttons in the same mode.

## Known gaps (next iterations)

| Gap | Why / next step |
|---|---|
| MCP writes need the studio open | The approval prompt is the studio's dialog, so a closed studio means a refused write. Client-side elicitation (MRTR) is implemented in the tool but **not shipped**: the SDK's attribute-tool pipeline turns `InputRequiredException` into a generic `-32603` instead of an `input_required` result (verified against a 2026-07-28 session). It needs `run_query` registered as a low-level handler first. |
| An agent's note stops at `open_in_studio` | `run_query` records the agent's `description` and `reference`; a statement merely opened as a tab has nowhere to keep them, and the human run of that tab is recorded as a user run. Carrying the note on the tab would close the gap. |
| `larik-mcp` only resolves in an installed package | The manifest declares the execution alias and `dotnet publish` puts `Larik.Mcp.exe` beside `Larik.exe`, so an installed (MSIX/portable) build has the command on PATH. The `winapp run` dev layout regenerates its `AppX` folder and drops the copied EXE, so a debug-identity package has a dangling alias; Settings falls back to the build-output path there. || SQL Server read-only is best-effort plus one layer | The classifier plus an always-rolled-back transaction stop transactional writes, but non-transactional effects (some extended procedures, linked-server writes reachable from a misjudged read) are outside it. A read-only login remains the only hard guarantee; the UI copy should say so. |
| MongoDB read-only rests on the gate alone | MongoDB has no server-side read-only session, so the add-on proves reads structurally (the translator for SQL, an allow-list for mongosh) instead of rolling back. A translator bug or an unnoticed write path would not be caught by the server; a read-only login remains the only hard guarantee. |
| Three providers ship | SQL Server, PostgreSQL and the in-memory Demo. MongoDB ships as an add-on from its own repository (`dwifuady/larik-mongodb`). |
| Updates are full downloads and unsigned | Each release downloads the whole ZIP or installer; there are no delta patches. The updater trusts TLS plus the release's `SHA256SUMS.txt` and fails closed when that file is missing, unreachable or incomplete; the builds are not Authenticode-signed, so signing the GitHub artifacts is still future work. A portable copy in a read-only folder cannot update in place and points at the new ZIP instead. |
| MongoDB is a T-SQL surface over a NoSQL engine | The provider translates your T-SQL into aggregation pipelines / write commands and passes mongosh (`db.c.method(…)`) through. Deliberately limited: single-column `JOIN … ON` (a multi-key ON is rejected), an `INSERT` column list is recommended (bare `VALUES` store under generated keys), a handful of mongosh methods, and no multi-document transactions yet (`BEGIN TRAN` errors). The result-tab *Generated query* strip shows the pipeline that actually ran. |
| Routines cover procedures, not functions | `RoutineSchema` already models `Function`, but SQL Server reads `sys.procedures` only and completion offers procedures only after `EXEC`/`CALL`. PostgreSQL reads functions too, but they are not offered in expression positions yet. Adding `FN`/`IF`/`TF` objects and expression-position function completion is the next step. |
| PostgreSQL overloads collapse to one routine | The contract identifies a routine by schema + name, so the provider keeps the first overload's signature instead of showing two `CALL` candidates with the same name. A contract-level routine identity is the fix. |
| Pinned inspector is session-only | The pin and its 300 px width reset on restart; persist them in `app_state` with the window rectangle if it becomes part of the daily layout. |
| Completion context is token-based | Subquery aliases and `UPDATE ... FROM alias` targets still need full statement parsing (the Tauri app uses an AST). Join fallbacks for providers without foreign keys stay name heuristics. Keyword/function/table-context lists come from the active dialect (`TSqlDialect`/`PostgresDialect` today). |
| Reference previews need an unambiguous column map | Shift+Space maps a result column to its source table with the same lexical FROM/JOIN resolver as completion. A qualified select-list column (`[s].[Id]`, `s.Id AS x`) is attributed by its qualifier, but an unqualified column whose name exists on several joined tables, a wildcard projection (`s.*`) and a multi-statement batch fall back to the value preview instead of risking the wrong foreign key; a SQL AST would close this. |
| Current-statement splitting is lexical | Each provider owns its splitter (`IEditorLanguage`). T-SQL handles strings, identifiers, comments, indented `GO` statements and `GO` batch splitting for F5; PostgreSQL adds dollar-quoted bodies, `E'...'` strings, quoted identifiers and nested comments. Semicolons inside parenthesised `CREATE RULE`/`BEGIN ATOMIC` bodies and nested `BEGIN/END` awareness still need the same AST work as completion. |
| A native crash leaves breadcrumbs, not a dump | The diagnostics log catches managed exceptions and writes the action in progress, so a provider that dies natively (access violation, stack overflow) still shows the last operation. There is no minidump or crash-upload path yet; adding `MiniDumpWriteDump` behind an opt-in setting is the next step if driver crashes keep showing up. |
| Notes anchor to text, not to a result | A note follows the statement it was written on and survives reloads; formatting or replacing the whole document is one large edit, and if the fingerprint no longer matches the note waits as **Anchor lost** rather than guessing. Notes on a result cell/column and a `-- @note` export are the next step: they need a stable column identity (or a saved result) that a cell does not have. |
| Result rows are capped, not paged | The provider stops at 5,000 rows (100,000 ceiling) to bound memory. Paging/continuation would need a stable ordering contract per driver; start there if deep result browsing becomes a requirement. |
| Inline grid editing needs a provable row identity | A cell is writable only when the result maps each column to one base table and includes that table's complete primary key. Qualified and aliased columns are attributed from the select list; CTEs/derived tables, views, tables without a key, wildcard projections (`s.*`) and date/time key columns stay read-only (the status bar says why). A rowversion concurrency token would detect a row changed by someone else between reading and saving. |
| File settings browse existing files only | **Browse…** opens a file open picker. Creating a new database file is done by typing the path (the provider's create-if-missing setting decides what happens next); a save picker would add a "new vs open" decision to a form that does not need one until users ask. |
| A failing statement stops the rest of its GO batch | SQL Server executes a GO batch natively, so the first server error ends the remaining statements in that batch. F5 already sends each `GO` batch separately; split-and-execute per statement as well (as the Tauri drivers do) if every statement must report independently. |
| `GO n` repeat counts are parsed but not expanded | The splitter accepts `GO 10` and sends the batch once. Expand it in `SplitBatches` if scripts rely on SSMS's repeat behaviour. |
| No autocommit / manual-commit switch, no isolation dropdown | Deliberately mirrors SSMS for SQL Server: each statement autocommits, `BEGIN TRAN`/`COMMIT` are explicit, and isolation is the server default (`SET TRANSACTION ISOLATION LEVEL` remains available per tab). A DBeaver/DataGrip-style manual-commit mode is a product decision, not a SQL-standard requirement. |
| App exit has no transaction prompt | Closing one tab or disconnecting is guarded and rolls back; closing the whole app relies on SQL Server rolling back when the process's sessions end. |
| Tab organisation is one level | Groups and pinned folders ship; nested groups, drag-one-pinned-tab-onto-another stacking, dragging a group header to reorder groups, a manual group colour picker and groups that span workspaces are not. Command palette and MCP remain future work. |
| No snippet import | The manager handles built-ins and custom snippets; DBeaver template XML import from the web app is not ported yet. |
