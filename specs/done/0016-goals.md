# Spec 0016 — Hedefler: monthly collected-revenue targets and Hedefe göre durum

- Status: Shipped
- Mode: lite
- Plan: `specs/plans/0016-plan.md`
- Self-critique: done

## Intent
The founding question of the product, "hedefin neresindeyiz?", still has no answer in the app: the
rail shows "Hedefler — YAKINDA" and the Karne a "Hedefe göre durum — Yakında" card. Since specs 0009
and 0015 the actual side exists (collections, and the Karne's cash-basis "Tahsil edilen"). With this
spec the Kurum Sahibi (Owner) sets a collected-revenue target for each month of a year on a new
Hedefler screen, beside last year's collections for the same months (brief Flow C); every target
change is kept in a history nobody can edit (BR-11), so "lowering the target to hit it" stays
visible; and the Karne shows, for the selected period, target → collected, the percentage, what is
left and how many days remain. Success: an Owner enters a year of targets in one sitting, the Karne's
target figure for any period is the sum of its months, its collected figure is exactly the Karne's
"Tahsil edilen", and no role sees a figure it may not see elsewhere. Not done: metrics other than
collected revenue (B-3), manual quarter targets (Q3), fiscal-year periods (Q2), a target series on the
Karne chart (Q5), entry helpers, targets per person or job, projections, notifications.

Decided definitions (from `docs/domain.md`; Q1–Q10, recorded in the Self-critique):
- *Target* = an amount per (organization, calendar month, metric `COLLECTED_REVENUE`); quarter and year
  targets are sums of months (BR-10, first sentence). A month may have no target.
- *Actual* ("Tahsil edilen") = the sum of the organization's non-cancelled collections whose collection
  date falls in the month (BR-9, spec 0015 Requirement 1); never entered.

## Requirements
1. **Hedefler screen and menu.** The rail item "Hedefler" becomes a working link for every role (the
   "YAKINDA" tag and the "yakında, henüz kullanılamıyor" name go). The screen opens on the current
   calendar year in the organization's time zone and offers a Yıl chip with the previous, the current
   and the next calendar year (Q2, Q6). The heading names the year ("Hedefler — 2026") with the line
   "Tahsil edilen gelir hedefi · aylık · <yıl> takvim yılı · Tüm tutarlar KDV hariç".
2. **Read view.** For the selected year the screen shows:
   - three figures: the year target (sum of the months that have a target, with "<n> ayın toplamı"),
     the year's Tahsil edilen with its percentage, and the previous year's Tahsil edilen;
   - a table with one row per month — Hedef, Tahsil edilen, Fark (= Tahsil edilen − Hedef), % (= Tahsil
     edilen ÷ Hedef as a whole percent, halves away from zero) and Geçen yıl (the previous year's Tahsil
     edilen of the same month) — a subtotal row after each quarter ("1. çeyrek" … "4. çeyrek") and a
     "Yıl toplamı" row; quarter and year rows are sums of their months;
   - a monthly chart of Hedef (grey) and Tahsil edilen (blue) with the kit's text description and
     "Tablo olarak göster" alternative;
   - the change history of Requirement 6 and a note card "Hedef beslemesi" stating how Tahsil edilen is
     computed and that quarter and year targets are sums of months.
3. **Dashes and markers.** A month without a target shows "hedef yok" and "—" for Fark and %. A month
   that has not begun shows "—" for Tahsil edilen, Fark and %; the current month is tagged "devam
   ediyor" and shows its figures so far. A target sum of ₺0 shows "—" for % (never a division by zero).
   A negative Fark is a minus sign in ink, never red (as spec 0015 Q6); a positive one has "+".
4. **Edit (Owner).** "Hedefleri düzenle" turns the table into a form for the selected year: one amount
   field per month prefilled with the saved target (empty when none), and beside each the previous
   year's and this year's Tahsil edilen. A line under the table shows "Girilen toplam: ₺… · kaydedilmedi"
   as a typing aid (as the spec 0009 plan editor; saved totals always come from the server) and a
   "değişti" marker beside every field that differs from the saved value. "Kaydet" saves the twelve
   months in one request; "Vazgeç" returns to the read view without saving. A year with no target at all
   shows "<yıl> için hedef girilmedi" with "Hedefleri gir" (Owner) instead of the table.
5. **Field rules.** An amount is a whole number of liras from 0 to 999.999.999, typed with digits and
   optional dot thousands separators ("250000" and "250.000" are the same); leading/trailing spaces are
   trimmed; an empty field means "no target" (clearing a saved target removes it); ₺0 is a valid target
   and is not the same as no target. Refused, with the message under the field: kuruş ("Kuruş girilmez;
   tam lira yaz."), a negative value ("Tutar 0 veya daha büyük olmalı."), above the maximum ("Tutar en
   çok 999.999.999 olabilir."), anything else ("Geçerli bir tutar yaz."). A form with any refused field
   saves nothing, shows "<n> ayda hata var. Hiçbir şey kaydedilmedi." and moves focus to the first refused
   field. The server applies the same rules and refuses the whole save (Q8).
6. **History (BR-11, BR-14).** A save writes, for every month whose target changed (set, changed or
   cleared) and only for those, one append-only record with the month, old value ("—" when none), new
   value ("—" when cleared), the actor and the time, in the same transaction as the change. A save that
   changes nothing writes nothing and reports "Değişiklik yok.". The history panel lists the selected
   year's changes newest first, grouped per save under "<gg.aa.yyyy ss:dd> · <ad soyad>" (organization
   time zone); a change recorded on or after the first day of its month is tagged "ay başladıktan sonra"
   (Q7). A group of more than three changes is collapsed to "<n> ayın hedefi kaydedildi" with its lines
   behind a disclosure. The history cannot be edited or deleted by anyone; the actor's name is shown even
   if the user was later deactivated (spec 0012).
7. **Saving behaviour.** While saving, fields and buttons are disabled and the button reads
   "Kaydediliyor…"; a double click sends one request. Success returns to the read view with figures
   reloaded from the server and the green banner "<yıl> hedefleri kaydedildi. <n> ay değişti: <aylar>.
   Değişiklik olay kaydına yazıldı.". A network or server failure shows "Kaydedilemedi." without technical
   detail, keeps every typed value and leaves the form open.
8. **Concurrent saves.** A save based on a year whose targets another Owner saved after the form was
   opened is refused as a conflict: nothing and no history is written, and the amber banner "<yıl>
   hedefleri bu arada değişti. … Hiçbir şey kaydedilmedi." offers "Yeniden yükle", which reopens the form
   with the current values (typed values are discarded, the banner says so).
9. **Karne — Hedefe göre durum.** The "Yakında" card is removed. A dark band "Hedefe göre durum" sits at
   the top of the Karne, under the Dönem chip and above the four v1 cards (Q4); the third row keeps
   Gelir − gider and Geciken tahsilat as two cards. For the selected period (Bu ay, Bu çeyrek, Bu yıl —
   spec 0008's calendar periods) the band shows:
   - "<dönem> hedefi → tahsil edilen", the period target (sum of the targets of its months that have
     one) and the period's Tahsil edilen, which is the same figure as the Gelir − gider card's Tahsil
     edilen for that period;
   - the percentage (whole, halves away from zero; may exceed 100), a progress bar filled to the
     percentage and capped at full, and "Kalan ₺… · <d> gün kaldı (bugün dahil)" where d = last day of
     the period − today + 1 in the organization's time zone; when Tahsil edilen ≥ target, "Hedef ₺…
     aşıldı" instead of "Kalan" (Tahsil edilen equal to the target shows "Hedefe ulaşıldı");
   - the basis line "Tahsilat tarihine göre · iptal edilen tahsilatlar hariç · KDV hariç";
   - the info tag "hedef dönem içinde değişti" when a target of any month of the period was set, changed
     or cleared on or after the period's first day (Q7);
   - when some months of the period have no target: "<ay adları> için hedef yok — hedef <n> ayın
     toplamı" (Q8); when none has one: "Hedef girilmedi", the period's Tahsil edilen, "Hedefleri kurum
     sahibi Hedefler menüsünden girer." and no percentage or bar; when the target sum is ₺0: "Hedef ₺0",
     no percentage and no bar.
   The band has no link (as spec 0015 Q5). The Karne's monthly chart is unchanged (Q5).
10. **Roles.** Owner reads and writes targets. Finance and Viewer read the Hedefler screen (no
    "Hedefleri düzenle"; the line "Hedefleri yalnız kurum sahibi değiştirir.") and see the Karne band.
    Sales sees Hedefler — Yetki yok ("Hedefler kurum sahibi, finans ve görüntüleyiciye açık. Rolün:
    SATIŞ", "Karne'ye dön"), gets no band on the Karne, and no target, percentage or Tahsil edilen value
    is ever sent to it (Q1; consistent with spec 0015's Gelir − gider rule). Any write by Sales, Finance
    or Viewer is refused (403) and writes nothing; a caller without a session is refused (401).
11. **Tenancy.** Targets, history and every figure come only from the caller's organization, taken from
    the session; an organization id in the body, query or header is ignored; another organization's
    targets are never read, counted or changed.
12. **Figures come from the server.** Monthly, quarter and year sums, differences, percentages, remaining
    amounts, days left and the "changed during period" flag are computed by the server; the front end
    formats them (only the edit form's typing aid adds typed values). The band arrives in the Karne's one
    request per period (spec 0008 Requirement 9). Money is TRY excluding VAT; targets are whole liras,
    actuals keep kuruş and are summed exactly in decimal; display uses the existing formatters (`₺900K`,
    `₺2,67M` in the band and figures, `₺180.000` in the table).
13. **Calendar periods (Q2).** Months, quarters and years are calendar periods bounded by local midnight
    in Europe/Istanbul, as in specs 0008 and 0015. The fiscal-year start stored by spec 0011 is still not
    used; the Ayarlar hint under it changes to "Mali yıl başlangıcı henüz kullanılmıyor: Karne ve Hedefler
    takvim yılıyla çalışır."
14. **States.** Hedefler: Liste (Kurum Sahibi), Yıl seçimi, Hedef yok, Yükleniyor, Düzenle, Doğrulama
    hatası, Kaydediliyor, Kaydedildi, Başkası değiştirdi (409), Kaydedilemedi, Yüklenemedi, Salt okunur
    (Finans; Görüntüleyici the same), Yetki yok (Satış). Karne: Hedefe göre durum (Bu çeyrek), Bu ay, Bu
    yıl, Hedef aşıldı, Eksik ay, Hedef girilmedi, Yükleniyor (band as a dark skeleton), Satış (no band),
    Telefon (band first, one column). On the Karne error state the band is absent (spec 0015 error panel);
    on Karne Boş (no quote) the band still shows (targets and collections exist without quotes).
15. **Performance.** The Hedefler screen and the Karne each answer under 2 s for an organization with
    the volumes of spec 0015 Requirement 13 plus three years of targets and 500 history records.
16. **Demo data.** On the day the Development seed runs, the demo organization has targets for every month
    of the current and previous calendar year and at least one history change made after its month began,
    so Bu çeyrek and Bu yıl show a filled band; Development only, idempotent (a second run adds nothing),
    no change to existing demo records.

## User experience
- **Flow:** Owner → rail "Hedefler" → current year's table, chart and history → "Hedefleri düzenle" →
  type the monthly amounts, reading last year's collections beside them → "Kaydet" → banner, refreshed
  table, a new group at the top of the history → rail "Karne" → the dark band at the top reads target →
  collected, %, remaining and days left for the selected period; changing the Dönem chip refreshes it.
  Finance and Viewer read the same screen without editing. Sales opening Hedefler gets Yetki yok and
  sees the Karne without the band.
- **States:** as Requirement 14. No separate "no permission" state on the Karne: Sales simply has no band.
  The Hedefler screen is a desktop entry screen (`docs/design.md`, Responsive); only the Karne gets a
  phone tab.
- **Design reference:** https://claude.ai/artifact/HwvR2LMjZgFByfgf7C16TF — version `1796928726-833a` —
  source `company-scorecard.design/0016-goals.html` (outside the repo; visual language 1796558008-b9cf).
  The mockup is drawn with the recommended answers to Q1–Q10, which the owner then accepted; a header
  line that still calls them pending carries no meaning for VERIFY. Tabs (index):
  Hedefler — 0 Liste (Kurum Sahibi) · 1 Yıl seçimi · 2 Hedef yok (2027) · 3 Yükleniyor · 4 Düzenle ·
  5 Doğrulama hatası · 6 Kaydediliyor · 7 Kaydedildi · 8 Başkası değiştirdi (409) · 9 Kaydedilemedi ·
  10 Yüklenemedi · 11 Salt okunur (Finans) · 12 Yetki yok (Satış); Karne — 13 Hedefe göre durum (Bu
  çeyrek) · 14 Bu ay · 15 Bu yıl · 16 Hedef aşıldı · 17 Eksik ay · 18 Hedef girilmedi · 19 Yükleniyor ·
  20 Satış · 21 Telefon. Sample data is invented and marked as such; its Karne figures agree with the
  0015 mockup (Bu çeyrek Tahsil edilen ₺680K, Bu yıl ₺2,41M). New patterns (accepted at the gate):
  the full-width dark target band with progress bar and large percentage (the design reference's "dark
  card with a progress bar", drawn as a band); the dashed info tags "hedef dönem içinde değişti", "ay
  başladıktan sonra", "devam ediyor"; the in-table edit form with a "değişti" marker per field and a
  typing-aid total in the form footer; the change-history side card grouped per save; quarter subtotal
  rows inside the table.
- **Accessibility:** the progress bar is a `progressbar` with its value and a text equivalent ("yüzde
  76"); the target → collected arrow has an accessible name; the percentage and "aşıldı/kalan" are text,
  not colour; every amount field has a visible month label, `inputmode="numeric"`, `aria-invalid` tied to
  its message, and focus moves to the first refused field; banners are announced (`role=status` /
  `alert`); the year chip works as the Dönem chip (arrow keys, Enter, Esc); tables have a caption and
  column headers; the history disclosure is a native `details`; 44 px targets, visible focus, WCAG AA
  contrast (muted text on white and light text on the dark band); the Karne phone layout is one column at
  390 px.

## Constraints & out of scope
- Sensitive area: Tenant isolation · Money calculations · Authorization · Audit history
  (`docs/domain.md`) — clarify was not folded (Q1–Q10 answered by the owner at the gate); no one-pass review; every fix
  round re-reviewed; the isolation, money, authorization and history criteria are each proven red by one
  deliberate break; ship stops for the owner (UI spec).
- Builds on specs 0005 (shell, Yetki yok), 0007 (kit, bar chart with a target series), 0008 (Karne,
  periods, single load), 0009 (collections), 0011 (Ayarlar, fiscal-year start stored only) and 0015
  (Tahsil edilen definition, Sales scope on the Karne). Spec 0012 (users) is in flight: history shows the
  actor's name whatever the user's status; no dependency in either direction beyond that.
- **Supersedes in part:** spec 0015 Requirement 11 and the AC-12 / AC-13 parts that pin the "Yakında"
  Hedefe göre durum card and the three-card third row; spec 0005 AC-6 for the Hedefler menu item only
  (it is no longer "coming soon"); spec 0011's fiscal-year hint wording. The tests that pin exactly those
  points (`Nav.test.tsx` Hedefler "yakında" item, the Karne "Yakında" card tests, the
  `OrganizationForm.test.tsx` hint text) are replaced because the behavior is replaced, not weakened;
  every other test stays.
- **Domain change:** BR-10's second sentence (a manual quarter target with a warning) is not built and is
  marked deferred (Q3); `docs/domain.md` gains the target definitions above. Targets are stored facts
  (amount per organization, month, metric); every figure built from them is derived at read time (BR-15).
- Docs to update at BUILD's docs step once approved: `docs/domain.md` (Target, Hedefler definitions,
  BR-10 note), `docs/architecture.md` (Targets API section), `docs/security.md` (targets: Owner writes;
  Finance and Viewer read; Sales none), `docs/design.md` (the target band pattern).
- Backlog entries created by the Q2, Q3, Q5 and Q9 decisions, added to `specs/backlog.md` at ship (numbers
  assigned then, after spec 0012's B-70–B-72): manual quarter targets with the difference warning (BR-10;
  Q3); fiscal-year periods for the Karne and Hedefler (Q2); a target-vs-collected series on the Karne chart
  (Q5); entry helpers — copy last year, spread a year amount over months (Q9 note). B-62's Hedefler half is
  closed by Requirement 1.
- Out of scope: metrics other than collected revenue (B-3); targets per salesperson, job, customer or
  category; manual quarter or year targets (Q3); fiscal-year periods (Q2); a target series or projection
  on the Karne chart (Q5); the 3-month projection; a reason or comment on a target change; approval of
  target changes; locking past months (BR-19: no month-close lock); Excel import or export of targets;
  e-mail or notifications; drill-down links from the band (B-64); a phone layout for the Hedefler screen;
  years outside previous / current / next (Q6).
- Size: two views of one capability — set targets (Hedefler) and read progress against them (Karne
  band) — with 15 criteria, above the ~8–10 guideline because four sensitive areas each carry a
  deliberate-break criterion. Split considered (Hedefler screen first, Karne band second); kept as one
  by the owner (Q10).

## Acceptance criteria
- [x] AC-1 — Read view, worked example (today 10.12.2026, Europe/Istanbul, year 2026): targets Oca–Ara ₺180.000, 180.000, 200.000, 200.000, 220.000, 220.000, 200.000, 150.000, 220.000, 300.000, 280.000, 320.000; collections per month ₺150.000, 170.000, 210.000, 190.000, 240.000, 200.000, 180.000, 120.000, 270.000, 250.000, 400.000,50, 30.000 → Ocak Fark −₺30.000 %83, Mart +₺10.000 %105, Kasım +₺120.000,50 %143, Aralık tagged "devam ediyor" %9; 4. çeyrek ₺900.000 / ₺680.000,50 / −₺219.999,50 / %76; Yıl toplamı ₺2.670.000 / ₺2.410.000,50 / %90; the three figures read ₺2,67M (12 ayın toplamı), ₺2,41M (%90), and the 2025 total; Geçen yıl shows 2025's monthly collections (Hedefler — Liste (Kurum Sahibi)).
- [x] AC-2 — Tahsil edilen per month counts exactly the non-cancelled collections dated in that month in Europe/Istanbul: a collection dated 01.10.2026 is in Ekim and one dated 30.09.2026 in Eylül; a cancelled collection is never counted; for every period the Karne band's Tahsil edilen equals the Gelir − gider card's Tahsil edilen and the sum of that period's months on Hedefler (one agreement test over the 0015 AC-1 data).
- [x] AC-3 — Dashes and sums: a month without a target shows "hedef yok" with "—" Fark and % and adds nothing to the target sums; a month not yet begun shows "—" Tahsil edilen, Fark and %; for 2027 every month shows "—" and the year shows "2027 için hedef girilmedi" with "Hedefleri gir" for an Owner only; a quarter whose targets sum to ₺0 shows "—" %; a negative Fark is ink with a minus sign, never red (Hedefler — Liste, Hedef yok (2027)).
- [x] AC-4 — Edit and save: an Owner changes Kasım 280.000 → 260.000 and Aralık 320.000 → 360.000 and saves; one request saves the year; exactly two history records are written (Kasım and Aralık, old and new value, actor, time), the read view reloads with Yıl toplamı ₺2.690.000, the banner names "Kasım, Aralık"; saving again with nothing changed writes nothing and says "Değişiklik yok."; clearing a month removes its target and records "₺… → —"; setting ₺0 stores a ₺0 target distinct from none; "Vazgeç" leaves without a request (Hedefler — Düzenle, Kaydedildi).
- [x] AC-5 — Field rules, client and server alike (server: 400 ProblemDetails naming the month, nothing saved): "250000" and "250.000" save ₺250.000; " 250.000 " is trimmed; 0 and 999.999.999 accepted; 1.000.000.000, "200.000,50", "-50.000", "12a" refused with the messages of Requirement 5; one refused month leaves all twelve unsaved and focus on the first refused field; the "Girilen toplam" aid shows "—" while any field is refused (Hedefler — Doğrulama hatası).
- [x] AC-6 — History: records are append-only (update and delete refused by the database and the DbContext, as the event log); every set, change and clear writes one record in the same transaction as the change (a forced failure after the write rolls back both); a refused, conflicting, unauthorized or no-change save writes none; the panel lists the year's changes newest first, grouped per save with time in Europe/Istanbul and the actor's name (also for a deactivated user); a change on 03.11.2026 to Ekim is tagged "ay başladıktan sonra", a change on 20.11.2026 to Aralık is not; a save of more than three changes is collapsed behind a disclosure (Audit history — proven red by one deliberate break: the history write removed from the save makes the history test fail) (Hedefler — Liste, Kaydedildi).
- [x] AC-7 — Concurrency: two Owners open 2026's form; the first saves; the second's save gets 409 ProblemDetails, writes no target and no history, and shows the amber banner with "Yeniden yükle", which reopens the form with the first Owner's values; the same change after reloading succeeds (Hedefler — Başkası değiştirdi (409)).
- [x] AC-8 — Saving behaviour: while saving, fields and buttons are disabled with "Kaydediliyor…" and a double click sends one request; a network or 500 failure shows "Kaydedilemedi." without technical detail, keeps every typed value and leaves the form open with Kaydet enabled (Hedefler — Kaydediliyor, Kaydedilemedi).
- [x] AC-9 — Karne band, worked example (AC-1 data, Ekim's target changed on 03.11.2026 from ₺360.000 to ₺300.000, Aralık's on 20.11.2026 from ₺300.000 to ₺320.000): Bu çeyrek shows "₺900K → ₺680K", %76, a bar at 76 %, "Kalan ₺220K · 22 gün kaldı (bugün dahil)" and the tag "hedef dönem içinde değişti"; Bu ay shows "₺320K → ₺30K", %9, "Kalan ₺290K · 22 gün kaldı" and no tag (Aralık changed before 01.12); Bu yıl shows "₺2,67M → ₺2,41M", %90 with the tag; on 31.12.2026 the days line reads "1 gün kaldı (bugün dahil)"; the band is first under the Dönem chip and the third row has exactly Gelir − gider and Geciken tahsilat; no "Yakında" card remains on the Karne (Karne — Hedefe göre durum (Bu çeyrek), Bu ay, Bu yıl).
- [x] AC-10 — Karne band edge states: Tahsil edilen ₺358.000 against ₺320.000 shows %112, a full bar and "Hedef ₺38K aşıldı"; equal amounts show %100 and "Hedefe ulaşıldı"; with Aralık's target empty Bu çeyrek shows target ₺580K (Ekim 300.000 + Kasım 280.000), %117, "Hedef ₺100K aşıldı" and "Aralık için hedef yok — hedef 2 ayın toplamı"; with no target in the period the band shows "Hedef girilmedi", the period's Tahsil edilen and no percentage or bar; with targets summing to ₺0 it shows "Hedef ₺0" without percentage or bar; while loading the band is a dark skeleton; on the Karne error state there is no band; on Karne Boş the band shows (Karne — Hedef aşıldı, Eksik ay, Hedef girilmedi, Yükleniyor).
- [x] AC-11 — Money: sums are exact (targets whole liras; actuals in decimal with kuruş, e.g. 0,10 + 0,20 collected = 0,30); percentages round halves away from zero (1 of 8 → %13, 1 of 200 → %1, 1 of 201 → %0); a ₺999.999.999 target in each of 12 months sums to ₺11.999.999.988 without overflow; remaining = target − Tahsil edilen; the front end renders exactly what the API sends (a response whose percentage does not match its parts is shown as given) (Money calculations — proven red by one deliberate break: a cancelled collection counted in the band, or a month without target counted as ₺0 in the percentage, makes the sum test fail).
- [x] AC-12 — Authorization: Owner reads and saves; Finance and Viewer read the screen (no "Hedefleri düzenle", the read-only line) and get the band; a save by Finance, Viewer or Sales gets 403 and writes nothing; Sales opening Hedefler sees Yetki yok with "Karne'ye dön" and its Karne response carries no target, percentage, remaining or Tahsil edilen value; a request without a session gets 401 (Authorization — proven red by two deliberate breaks: Finance added to the writers, and the band sent to Sales, each make a test fail) (Hedefler — Salt okunur (Finans), Yetki yok (Satış); Karne — Satış).
- [x] AC-13 — Tenant isolation: with targets, history and collections in organizations A and B, every figure, history line and save of a user of A involves only A, whatever organization id the body, query or header carries; a save by A never changes B's targets or history (Tenant isolation — proven red by one deliberate break: the tenant filter skipped on the target query makes the isolation test fail).
- [x] AC-14 — Calendar, menu, performance, demo: months, quarters and years are calendar periods in Europe/Istanbul and changing the fiscal-year start in Ayarlar changes no figure; the Ayarlar hint reads "Mali yıl başlangıcı henüz kullanılmıyor: Karne ve Hedefler takvim yılıyla çalışır."; the Yıl chip offers 2025, 2026 (default) and 2027 on 10.12.2026; the rail's Hedefler is a link for every role with no "YAKINDA"; the Budget tests answer under 2 s with the volumes of Requirement 15; after the Development seed Bu çeyrek and Bu yıl show a filled band and a second seed run adds nothing (Hedefler — Yıl seçimi).
- [x] AC-15 — UI states match the approved mockup tabs by the VERIFY checklist (`workflows/project-overrides.md`): all 22 tabs including Telefon (band first, one column); keyboard path, labels, `aria-invalid` tied to messages, focus to the first refused field, the progressbar's value and text, announced banners and WCAG AA contrast hold in each (all tabs).

## Definition of Done
- [x] Every acceptance criterion mapped to proof (test or reproducible observation)
- [x] `scripts/check` green
- [x] Independent review done; real findings fixed, noise rejected with written rationale, deferred ones in `specs/backlog.md`
- [x] Docs / ADRs updated if behavior or architecture changed (`docs/domain.md`, `docs/architecture.md`, `docs/security.md`, `docs/design.md` as listed above)
- [x] Spec moved to `specs/done/` (it becomes immutable there)

## Self-critique
Hostile-reader pass, 2026-12-10. Folded into the text: (1) the running month and months not yet begun
were undefined — "devam ediyor" with figures so far, and "—" (Requirement 3, AC-3); (2) "no target" and
"₺0" were one thing — empty clears, ₺0 is a target, and a ₺0 sum never divides (Requirements 3, 5, 9,
AC-4, AC-10); (3) days left had no rule — last day − today + 1 in Europe/Istanbul, "1 gün kaldı" on the
last day (Requirement 9, AC-9); (4) "changed during the period" had no rule — any set, change or clear
recorded on or after the period's first day, so a first entry made mid-period also tags it (Requirement
9, AC-9); (5) a save of twelve months could write twelve records — only changed months are written, a
no-change save writes nothing (Requirement 6, AC-4); (6) the Karne's two "Tahsil edilen" figures could
drift — one agreement criterion pins band, Gelir − gider and Hedefler together (AC-2); (7) the edit
form's running total is a front-end sum — allowed only as a labelled typing aid, as in the spec 0009
plan editor (Requirement 4); (8) history times and deactivated actors — organization zone, name always
shown (Requirement 6); (9) the replaced 0005/0011/0015 tests are named so no other test is dropped
(Constraints); (10) the worked examples were re-added by hand: the edit example now moves the year total (₺2.670.000 → ₺2.690.000) and the missing-month example sums to ₺580K (AC-4, AC-10; mockup re-published as version 1796928726-833a). Checked and left as written: leaving the form by the rail discards typed values without a
prompt (as the Ayarlar form); on 01.01.2027 the Yıl chip moves to 2026–2028 and 2025's targets stay
stored but are no longer selectable (Q6); entering the first targets in the middle of a quarter tags
that quarter "hedef dönem içinde değişti" — truthful, and gone from the next quarter.

Decisions on Q1–Q10 (spec gate, 2026-12-10, all as recommended), folded into the Intent, Requirements and
criteria:
- **Q1 Roles.** Owner sets targets; Finance and Viewer read the Hedefler screen and see the Karne band;
  Sales sees neither and never receives a target, percentage or Tahsil edilen value (Requirement 10,
  AC-12).
- **Q2 Calendar year.** Months, quarters and years are calendar periods for Hedefler and the Karne;
  fiscal-year periods are a later spec (backlog at ship); the Ayarlar hint is corrected now
  (Requirement 13, AC-14).
- **Q3 No manual quarter target.** Quarter and year targets are always sums of months; BR-10's second
  sentence is deferred (backlog at ship) (Constraints, Domain change).
- **Q4 Band placement.** A full-width dark band at the top of the Karne under the Dönem chip; the third
  row keeps Gelir − gider and Geciken tahsilat (Requirement 9, AC-9).
- **Q5 Karne chart unchanged.** The Hedef vs Tahsil edilen chart lives on Hedefler; a Karne chart switch
  is a backlog entry at ship (Requirements 2 and 9).
- **Q6 Editable years.** Previous, current and next calendar year, every month including past ones; no
  lock (BR-19) (Requirement 1, AC-14).
- **Q7 Visibility of target changes.** Both the history panel with "ay başladıktan sonra" and the
  "hedef dönem içinde değişti" tag on the Karne band (Requirements 6 and 9, AC-6, AC-9).
- **Q8 Amounts and partial periods.** Whole liras 0–999.999.999; empty = no target, ₺0 is a target; a
  period's target is the sum of its months that have one, compared with the whole period's Tahsil
  edilen, and the band names the months without a target (Requirements 5 and 9, AC-5, AC-10).
- **Q9 Last year beside the inputs.** Yes; entry helpers (copy last year, spread a year amount) are a
  backlog entry at ship (Requirement 4).
- **Q10 One spec.** Hedefler screen and Karne band ship together (15 criteria).

Owner decisions (2026-12-10, sadullahcihan: "Hepsini kabul, onaylıyorum", all as recommended; spec and its mockup https://claude.ai/artifact/HwvR2LMjZgFByfgf7C16TF version 1796928726-833a approved in one decision): Q1–Q10 decided as recorded above. Approved — sadullahcihan, 2026-12-10.

## Scorecard (fill at ship — honest numbers make the process improvable)
| Metric | Value |
|---|---|
| Spec revisions | 5 amendments (A-1..A-5) |
| Fix rounds | 1 (fix-1) |
| Review findings: real / noise / deferred | 5 / 7 / 1 |
| Regressions introduced | 0 |
| Bugs escaped to production | 0 |
