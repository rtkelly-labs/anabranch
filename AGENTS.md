# AGENTS.md

Oxbow is a tool for keeping a fork as upstream plus a stack of recorded changes. It is being designed; there is
no code yet. Start at [docs/index.md](docs/index.md).

## Where things live

- **Everything is in `docs/`**, an Open Knowledge Format (OKF 0.2) bundle. Every Markdown file there starts with
  YAML frontmatter: `type`, `title`, `description`, `status`, `tags`, `generated: { by, at }`. Keep it accurate
  when you write or change a document: `generated.by` is `claude-opus-5.5` (or whichever model and version you
  are), never a person, and never remove it. Do not add `verified`; only a person does that.
- **Decisions** are one file each in `docs/decisions/NNNN-<title>.md`, listed in `docs/decisions/index.md`. A
  decision is made by the maintainer (`decided.by`), not by an agent: propose it, and record it only once they
  agree. A later decision that changes one says which.
- **Design** is in `docs/design/`; the vision and roadmap are at the top of `docs/`.
- **`docs/log.md`** gets a dated line for every change in meaning to the documents.
- Root keeps only `README.md`, `LICENSE`, this file and `CLAUDE.md`. Community files (contributing, AI policy,
  code of conduct, security) are in `docs/`, where GitHub also finds them.

## Rules

- Follow [docs/AI_POLICY.md](docs/AI_POLICY.md): disclose AI assistance with commit trailers, and never remove
  attribution.
- Commit subjects are Conventional Commits (`docs: ...`, `feat(waves): ...`). History is linear; no merge
  commits.
- Write in British English, plainly, in short declarative sentences, matching the existing documents.
- Oxbow never opens issues or pull requests on an upstream project; neither do you.
