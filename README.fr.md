# HS-FastDelete

[English](README.md) · [Deutsch](README.de.md) · [Español](README.es.md) · **Français**

Supprimez fichiers et dossiers en un éclair – définitivement ou vers la Corbeille.

HS-FastDelete (en abrégé **HS-fDel**) supprime les grands dossiers contenant de nombreux fichiers bien plus vite que l’Explorateur Windows. Il s’utilise dans sa fenêtre, par un clic droit dans l’Explorateur ou en ligne de commande.

<p>
  <img src="docs/screenshot-fr-hell.png" alt="HS-FastDelete, apparence claire" width="49%">
  <img src="docs/screenshot-fr-dunkel.png" alt="HS-FastDelete, apparence sombre" width="49%">
</p>

## Fonctions

- **Supprimer définitivement** ou déplacer **vers la Corbeille** (par défaut). Les lecteurs réseau et les supports amovibles n’ont pas de Corbeille : la suppression y est définitive, après confirmation.
- **Menu contextuel de l’Explorateur :** « Supprimer avec HS-FastDelete » pour les fichiers et les dossiers ; la fenêtre s’ouvre avec tous les éléments sélectionnés (Windows 11 : sous « Afficher plus d’options »).
- **Ligne de commande** `HS-fDel.exe` pour les scripts, avec codes de sortie et Ctrl+C pour annuler.
- **Préréglages** (`*.fdel`) : enregistrez des chemins (y compris avec des caractères génériques comme `*.tmp`) et des options, relancez-les et automatisez-les avec le Planificateur de tâches Windows. Le dernier préréglage utilisé réapparaît au démarrage suivant.
- **Relance après erreurs :** si vous le souhaitez, jusqu’à 100 passes supplémentaires jusqu’à ce qu’il n’y ait plus d’erreur, par exemple quand un fichier était brièvement verrouillé ou qu’un serveur n’a pas répondu.
- **Journal** après chaque suppression : entrées, résultat, début, fin et durée, toutes les erreurs.
- **Sûr :** les liens (jonctions, liens symboliques) sont supprimés uniquement en tant que liens ; leur cible reste intacte. Les lecteurs et les dossiers de Windows, des programmes et de l’utilisateur sont protégés. Le programme demande confirmation avant une suppression définitive. Si vous ne le souhaitez pas, désactivez-la sous *Outils → Demander confirmation avant de supprimer définitivement* ; le choix est mémorisé. Si « Vers la Corbeille » est choisi et que des éléments se trouvent sur un lecteur réseau, la question est toujours posée.
- **La protection en écriture est respectée :** les fichiers en lecture seule (p. ex. dans `.git\objects`) ne sont **pas** supprimés définitivement par défaut : ils restent avec leurs dossiers, l’entrée est « partielle » (ce n’est pas une erreur) et le journal cite chacun d’eux. Pour les supprimer aussi, activez *Outils → Supprimer les fichiers en lecture seule (retirer la protection)* (mémorisé) ou utilisez `/readonly`.
- **Quatre langues :** français, allemand, anglais et espagnol ; au premier démarrage comme Windows (sinon l’anglais), modifiable dans le menu *Langue* ; également pour l’installation, la ligne de commande et le menu contextuel de l’Explorateur
- Apparence claire et sombre (suit Windows par défaut), thèmes à contraste élevé de Windows
- Accessible : contraste minimal selon WCAG 2.1 AA, police suivant la taille du texte de Windows, utilisation complète au clavier, messages d’état pour les lecteurs d’écran
- Programme 64 bits, aucun environnement d’exécution à installer

## À quelle vitesse ?

Mesuré avec `tools\Benchmark.ps1` sur un SSD NVMe (Intel Core i7-10750H, 6 cœurs/12 threads, Windows 11), médiane de 3 essais, données recréées à chaque fois :

| Scénario | Explorateur définitif | `rd /s /q` | HS-fDel définitif | Explorateur Corbeille | HS-fDel Corbeille |
|---|---:|---:|---:|---:|---:|
| 100 000 petits fichiers dans 1 111 dossiers | 39,39 s | 19,48 s | **5,99 s** (6,6×) | 20,37 s | **0,22 s** (92×) |
| 29 500 fichiers dans 9 841 dossiers (projet de développement) | 37,11 s | 9,01 s | **2,89 s** (12,8×) | 13,33 s | **0,51 s** (26×) |
| 1 100 fichiers de 2 Mo | 1,03 s | 0,53 s | **0,17 s** (6,0×) | 0,35 s | **0,09 s** (4,0×) |
| Lecteur réseau (NAS FRITZ!Box) : 1 560 fichiers dans 156 dossiers, 1 essai | 19,80 s | 15,34 s | **11,02 s** (1,8×) | – | – |

Sur le réseau, c’est surtout le serveur qui limite. Chaque fichier y coûte une requête, et les petits serveurs, comme le NAS d’un routeur, n’en traitent que quelques centaines par seconde. L’avance est donc plus faible qu’en local, mais reste nette. Le mode automatique utilise 8 threads sur le réseau ; davantage n’apporte rien sur les petits serveurs, et certains refusent quand les requêtes simultanées sont nombreuses. HS-FastDelete attend alors un instant et réessaie. Si des erreurs surviennent malgré tout, réduisez le réglage « Simultanés ».

Le facteur entre parenthèses se rapporte à l’Explorateur avec le même mode de suppression. C’est le moteur de suppression de l’Explorateur (shell Windows, comme avec Suppr ou Maj+Suppr) qui a été mesuré, sans sa fenêtre de progression et sans le comptage préalable de la boîte de dialogue ; dans le véritable Explorateur, c’est plutôt plus long. Lors de la création des données de test, Microsoft Defender analyse chaque nouveau fichier ; pour vos propres mesures, un Dev Drive ou une exclusion temporaire du dossier de test est recommandé.

## Pourquoi si rapide ?

| Explorateur | HS-FastDelete |
|---|---|
| compte d’abord tous les fichiers (progression, taille de la Corbeille) | aucun comptage préalable pour une suppression définitive |
| un seul thread | plusieurs threads, de préférence dans des dossiers différents |
| ouvre chaque fichier par son chemin complet | ouvre chaque dossier **une fois** et supprime les fichiers par rapport à ce dossier (`NtOpenFile` avec `RootDirectory`) : Windows n’a pas à résoudre le chemin pour chaque fichier |
| suppression classique (le fichier ne disparaît qu’après fermeture de tous les descripteurs) | suppression POSIX (`FileDispositionInformationEx`) : le nom disparaît immédiatement, y compris pour les fichiers en lecture seule, sans étape supplémentaire, s’ils doivent être supprimés |
| Corbeille : compte et vérifie chaque fichier | Corbeille : calcule la taille en parallèle et renomme l’élément directement sur le lecteur vers la Corbeille ; « Restaurer » fonctionne comme d’habitude |

## Utilisation

1. Faites glisser des fichiers et des dossiers dans la fenêtre ou choisissez-les avec « Ajouter des fichiers … » ou « Ajouter des dossiers … » ; ou faites un clic droit dans l’Explorateur : « Supprimer avec HS-FastDelete ».
2. Choisissez le mode : **Vers la Corbeille** ou **Supprimer définitivement**. Sous **Relancer**, vous fixez le nombre maximal de passes supplémentaires après des erreurs (0 à 100). Seules les entrées dont la suppression a échoué sont relancées. Le programme attend une seconde entre deux passes.
3. Cliquez sur **Supprimer**. « Afficher le journal » ouvre ensuite le journal.

### Préréglages et automatisation

*Fichier › Enregistrer le préréglage* enregistre les entrées de la liste avec le mode, le nombre de threads, les relances et « fermer la fenêtre » dans un fichier `*.fdel`. Au démarrage normal suivant, HS-FastDelete rouvre le dernier préréglage utilisé ; appelé depuis le menu contextuel de l’Explorateur, il n’affiche que les éléments sélectionnés. Les entrées qui n’existent plus lors d’une exécution ultérieure sont ignorées ; ce n’est pas une erreur.

Exécution automatique, par exemple dans le Planificateur de tâches Windows (*Outils › Copier la commande pour le Planificateur de tâches* place la commande dans le presse-papiers) :

```powershell
HS-fDel.exe "D:\Préréglages\Nettoyage.fdel" /yes /silent   # sans fenêtre
HS-FastDelete.exe "D:\Préréglages\Nettoyage.fdel" /auto    # avec fenêtre, se ferme ensuite
```

Les exécutions automatiques ne demandent pas de confirmation. Les éléments situés sur des lecteurs réseau ne sont alors supprimés que si le préréglage indique « définitivement ».

Un préréglage est un simple fichier texte (les noms des clés sont les mêmes dans toutes les langues) :

```text
# Préréglage HS-FastDelete
#Mode = Permanent
#Parallel = 0
#Close = 0
#Retries = 3
D:\Projets\App\obj
D:\Projets\App\bin
D:\Temp\*.tmp
```

`#Mode` est le mode (`Recycle` = Corbeille, `Permanent` = définitif), `#Close` ferme la fenêtre à la fin et `#Retries` est le nombre de nouvelles tentatives. Les préréglages avec les clés allemandes des versions précédentes s’ouvrent toujours ; à l’enregistrement, les clés anglaises sont écrites, et les versions antérieures à 1.5 ne les comprennent pas (elles utiliseraient la Corbeille).

### Journal

Après chaque suppression (fenêtre et ligne de commande), un journal est créé dans `%LOCALAPPDATA%\HubeSoft\HS-FastDelete\Protokolle` avec le préréglage, le mode, le début, la fin, la durée, chaque entrée et son résultat, le résumé, toutes les erreurs et tous les fichiers en lecture seule (conservés ou déprotégés). Les 200 derniers journaux sont conservés.

### Ligne de commande

```text
HS-fDel.exe <chemin> [<chemin> ...] [/recycle | /permanent] [/yes] [/parallel:<n>] [/silent]
HS-fDel.exe <préréglage.fdel> [/yes] [/silent] [les autres commutateurs l'emportent]
HS-fDel.exe /contextmenu:on | /contextmenu:off
```

| Commutateur | Signification |
|---|---|
| `/recycle` | déplacer vers la Corbeille (par défaut) |
| `/permanent` | supprimer définitivement (demande o/n, sauf avec `/yes`) |
| `/yes` | sans confirmation, pour les scripts |
| `/parallel:<n>` | nombre de threads, 1–64 (par défaut : automatique) |
| `/readonly` | supprimer aussi les fichiers en lecture seule (retirer la protection) ; sans ce commutateur, ils restent et figurent dans le journal |
| `/retry:<n>` | après des erreurs, jusqu’à n passes supplémentaires jusqu’à ce qu’il n’y en ait plus (0–100, par défaut 0) |
| `/silent` | n’afficher que le résultat |
| `/save:<fichier.fdel>` | enregistrer chemins et options comme préréglage, sans supprimer |
| `/nolog` | ne pas écrire de journal |
| `/contextmenu:on\|off` | ajouter ou retirer le menu contextuel de l’Explorateur pour l’utilisateur connecté |
| `/lang:de\|en\|es\|fr` | langue pour cet appel (aussi pour `HS-FastDelete.exe`) |

Sans `/lang`, la langue choisie dans le programme s’applique, sinon celle de Windows. Les commutateurs allemands des versions précédentes (`/endgueltig`, `/ja`, `/ruhig`, `/papierkorb`, `/schreibschutz`, `/wiederholen`, `/speichern`, `/keinprotokoll`, `/kontextmenue:ein|aus`) restent reconnus : les scripts et tâches planifiées existants fonctionnent sans modification.

Les caractères génériques sont autorisés dans la dernière partie du chemin (`D:\Temp\*.tmp`). Les chemins indiqués directement doivent exister ; les chemins manquants d’un préréglage sont ignorés. Codes de sortie : 0 = sans erreur, 1 = avec erreurs, 2 = annulé, 3 = appel, chemin ou mode non valide.

```powershell
HS-fDel.exe "D:\Projets\ancien"                     # vers la Corbeille
HS-fDel.exe D:\Build\obj D:\Build\bin /permanent /yes
HS-fDel.exe \\nas\donnees\temp /permanent
HS-fDel.exe D:\Build\obj D:\Temp\*.tmp /permanent /save:D:\Préréglages\Nettoyage.fdel
```

## Téléchargement et installation

Configuration requise : Windows 10 ou 11 (64 bits). Le .NET Framework 4.8 nécessaire fait partie de Windows.

| Fichier | Description |
|---|---|
| `HS-FastDelete_Setup.exe` | Programme d’installation (recommandé), en quatre langues. Installe pour l’utilisateur actuel sans droits d’administrateur, ajoute si vous le souhaitez le menu contextuel de l’Explorateur et ouvre les préréglages `*.fdel` par double-clic ; désinstallation via *Paramètres › Applications*. |
| `HS-FastDelete.zip` | Version portable : décompressez et lancez `HS-FastDelete.exe`. Menu contextuel via *Outils › Ajouter au menu contextuel de l’Explorateur*. |

Les fichiers sont disponibles sous [Releases](../../releases).

> **Remarque sur SmartScreen :** le programme et l’installation ne sont pas signés numériquement. Windows peut donc indiquer « Windows a protégé votre ordinateur » au premier lancement. Démarrez via *Informations complémentaires › Exécuter quand même*.

## Compiler soi-même

Nécessaire : un [SDK .NET](https://dotnet.microsoft.com/download) récent et, pour l’installation, [Inno Setup 6](https://jrsoftware.org/isinfo.php) (`winget install JRSoftware.InnoSetup --scope user`).

```powershell
.\build.ps1                                   # tests, programme, ZIP et installation → dist\
powershell -File tools\Benchmark.ps1          # vos propres mesures face à l'Explorateur
```

## Code signing policy

Free code signing provided by [SignPath.io](https://about.signpath.io), certificate by [SignPath Foundation](https://signpath.org).

- Committers and reviewers: [Kassi65](https://github.com/Kassi65)
- Approvers: [Kassi65](https://github.com/Kassi65)

Les fichiers du programme et l’installation sont compilés depuis ce dépôt par GitHub Actions ([release.yml](.github/workflows/release.yml)) et signés via SignPath ; chaque signature est approuvée manuellement.

Confidentialité : le programme ne transmet aucune information à d’autres systèmes du réseau, sauf demande expresse de l’utilisateur ou de la personne qui l’installe ou l’utilise. (Original : « This program will not transfer any information to other networked systems unless specifically requested by the user or the person installing or operating it. »)

## Licence

HS-FastDelete est publié sous [licence MIT](LICENSE.txt) – © 2026 [HubeSoft](https://hubesoft.de).
Page du programme : [hubesoft.de/projekte/hs-fastdelete](https://hubesoft.de/projekte/hs-fastdelete/)
