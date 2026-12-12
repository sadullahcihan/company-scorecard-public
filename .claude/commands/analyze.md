---
description: "Segment ANALYZE: intent → clarify → spec → spec approval. Always stops at the handoff."
argument-hint: short feature description
---
Read AGENTS.md, docs/roles/analyst.md, and workflows/segments.md. Run the ANALYZE segment for:
$ARGUMENTS

Follow the segment contract exactly: entry check (no twin spec), prompts/clarify.md then
prompts/spec.md, the spec approval gate, set "Status: Approved", write the handoff, STOP.
Never produce a plan, a plan suggestion, or code.

A spec whose User experience is not "none" follows workflows/project-overrides.md "Mockup-backed
UI specs": publish its mockup (private artifact, versioned) before the approval gate and approve both
in one decision.
