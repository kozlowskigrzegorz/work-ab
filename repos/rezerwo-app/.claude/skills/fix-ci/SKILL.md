---
name: fix-ci
description: Koordynuje naprawę Rooms CI dla PR-a uczestnika. W pętli przekazuje SHA, nazwę joba i log agentowi ci-fixer, sprawdza jego diff, commituje, pushuje i czeka na CI, aż Unit i E2E będą zielone dla tego samego SHA. Wywołaj tylko przez /fix-ci.
disable-model-invocation: true
---

Wywołuj tylko przez `/fix-ci`, z `repos/rezerwo-app`. Jesteś koordynatorem. Kod naprawia agent `ci-fixer`. Ty sprawdzasz diff, commitujesz, pushujesz i czytasz CI.

```
ci-fixer naprawia kod → koordynator sprawdza diff → commit i push → CI (Unit i E2E)
        ↑                                                             │
        └──────────── błąd: SHA, nazwa joba i log ────────────────────┘
                                                  OK → oba zielone dla tego samego SHA
```

## 0. Przygotowanie

1. Ustal gałąź (`git branch --show-current`) i PR: `gh pr list --repo jploskonka/work-ab --head "$branch" --state open --json number,url`. Bez otwartego PR-a zatrzymaj się i odeślij do `/PR`.
2. Sprawdź, że drzewo robocze jest czyste, a `HEAD` jest wypchnięty (`git status -sb`). W przeciwnym razie zatrzymaj się i pokaż stan.
3. Zapisz `HEAD` jako `$start`.
4. Raz, przed pierwszą iteracją, poproś uczestnika o wyraźną zgodę na cykl napraw, commitów i pushy na tę gałąź PR-a (wymóg W5 z `../../AGENTS.md`). Bez zgody zatrzymaj się. Później nie pytaj o każdą iterację, chyba że narzędzie samo wymaga zgody.

## 1. Odczyt CI dla bieżącego SHA

1. `$sha = git rev-parse HEAD`.
2. Znajdź run Rooms CI dla tego SHA w repozytorium warsztatu: `gh run list --repo jploskonka/work-ab --branch "$branch" --workflow "Rooms CI" --json databaseId,headSha,status,conclusion --limit 10`. Wybierz run, którego `headSha` równa się `$sha`. Wyników innych SHA nie uznawaj.
3. Jeśli takiego runu nie ma albo jest w toku, czekaj w pętli Bash (`sleep 20` między odczytami, najwyżej ~10 minut). Po tym czasie zatrzymaj się i zgłoś to uczestnikowi. Jeśli run czeka na zatwierdzenie uruchomienia, zatrzymaj się i poproś o zgłoszenie tego prowadzącemu.
4. Odczytaj joby: `gh run view <id> --repo jploskonka/work-ab --json jobs -q '.jobs[] | "\(.name) \(.conclusion)"'`.
   - **Unit `success` i E2E `success`** dla tego samego `$sha`: przejdź do kroku 4. Stan `skipped` nie jest sukcesem.
   - W przeciwnym razie weź pierwszy nieudany job (Unit przed E2E) i jego log: `gh run view <id> --repo jploskonka/work-ab --log-failed`. Usuń kody ANSI i prefiksy czasu, zostaw ostatnie ~150 istotnych linii.

## 2. Zlecenie dla ci-fixer

Uruchom **nową** instancję agenta `ci-fixer` dla każdej iteracji. Przekaż w poleceniu:
- `SHA: $sha`;
- `job: <nazwa joba>`;
- `log:` wycinek logu;
- uwagi z poprzedniej iteracji, jeśli odrzuciłeś diff albo ten sam job padł znowu.

Nie podawaj własnej hipotezy przyczyny. Agent ma ją ustalić z logu i kodu.

## 3. Przegląd diffu, commit i push

1. Sam przejrzyj `git status --short` i `git diff`. Odrzuć diff i wróć do kroku 2 z uwagami, jeśli:
   - zmienia coś poza kodem aplikacji (`api/src/**`, `web/apps/**`, `web/packages/**` bez testów), np. testy, `../rezerwo-e2e`, workflowy, lockfile'e, konfigurację;
   - osłabia lub omija test, zawiera sekrety, `.env` lub `*.db`;
   - wykracza poza przyczynę błędu z logu.
2. Uruchom szybkie sprawdzenie lokalne właściwe dla zmienionej części (`web`: `npm exec -- vitest run`; `api`: `./check.sh api`).
3. Jeśli agent zgłosił, że poprawka wymaga zmiany poza kodem aplikacji, zatrzymaj pętlę i przedstaw to uczestnikowi.
4. Commituj tylko zmienione pliki aplikacji: `git commit --only -- <ścieżki>`. Opis w formie `fix(<obszar>): …`, z przyczyną w treści.
5. `git push origin "HEAD:refs/heads/$branch"`. Bez force; nigdy do upstream.
6. Wróć do kroku 1 z nowym SHA.

Limit: 5 iteracji albo 2 nieudane próby naprawy tego samego testu. Po jego przekroczeniu zatrzymaj się i pokaż uczestnikowi stan, ostatni log i diff.

## 4. Zakończenie

Pokaż uczestnikowi:
- SHA, dla którego Unit i E2E są zielone, z linkiem do runu i do karty **Checks** PR-a;
- `git log --oneline $start..HEAD` i `git diff $start HEAD`;
- dla każdej iteracji: job, przyczynę i plik:linię poprawki;
- czego nie sprawdzono lokalnie (np. E2E bez Chromium).

Nie scalaj PR-a.
