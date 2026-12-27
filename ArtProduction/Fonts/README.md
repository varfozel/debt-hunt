# Три шрифти гри

`fonts.py` робить `DebtHunt-Text`, `DebtHunt-Strong` і `DebtHunt-Stamp` з вільного Inter: лишає потрібні знаки, задає товщину, а для Stamp псує краї, як на відбитку. У робочій теці ([як](../README.md)):

```
cd D:/dh/look/fonts && "$PY" fonts.py
```

`Inter.raw` і `Inter.json` це сам Inter, ліцензія в `OFL.txt` (SIL Open Font License 1.1); її текст мусить лишатися поруч зі шрифтами. Якщо в грі з'явиться знак, якого немає, допишіть його в `fonts.py`.

Перевірено: з цієї теки виходять ті самі файли, що й у грі.
