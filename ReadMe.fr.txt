HS-FastDelete 1.5.0
===================
HubeSoft – Licence MIT – https://hubesoft.de

Supprimez fichiers et dossiers en un éclair – définitivement ou vers la Corbeille

HS-FastDelete (en abrégé HS-fDel) supprime les grands dossiers contenant de
nombreux fichiers bien plus vite que l'Explorateur Windows, vers la Corbeille ou
définitivement. Les lecteurs réseau et les supports amovibles n'ont pas de
Corbeille ; la suppression y est toujours définitive.

Installation
------------
Configuration requise : Windows 10 ou 11 (64 bits).

Avec le programme d'installation (recommandé) :
  Lancez HS-FastDelete_Setup.exe et suivez l'assistant. Aucun droit
  d'administrateur n'est nécessaire. HS-FastDelete figure ensuite dans le menu
  Démarrer ; suppression via Paramètres Windows > Applications.

Remarque sur Windows SmartScreen :
  Le programme et l'installation ne sont pas signés numériquement. Au premier
  lancement, Windows peut donc indiquer "Windows a protégé votre ordinateur" ou
  "Éditeur inconnu". Démarrez via "Informations complémentaires" > "Exécuter
  quand même".

Sans installation (version portable) :
  Décompressez le fichier ZIP et double-cliquez sur HS-FastDelete.exe.

Langue
------
Français, allemand, anglais et espagnol. Au premier démarrage, la langue
d'affichage de Windows s'applique (autres langues : anglais) ; elle se change
dans le menu "Langue". Le choix vaut aussi pour la ligne de commande et pour
l'entrée du menu contextuel de l'Explorateur. Pour un seul démarrage :
/lang:de|en|es|fr.

Utilisation
-----------
1. Faites glisser des fichiers et des dossiers dans la fenêtre ou choisissez-les
   avec "Ajouter des fichiers" ou "Ajouter des dossiers".
2. Choisissez le mode : "Vers la Corbeille" (par défaut) ou "Supprimer
   définitivement". "Relancer" : après des erreurs, jusqu'à ce nombre de passes
   supplémentaires (0 à 100) jusqu'à ce qu'il n'y en ait plus. Seules les
   entrées dont la suppression a échoué sont relancées.
3. Cliquez sur "Supprimer". Avant une suppression définitive, le programme
   demande confirmation. Cela se désactive sous Outils > "Demander confirmation
   avant de supprimer définitivement" (mémorisé). La question est toujours
   posée si "Vers la Corbeille" est choisi et que des éléments se trouvent sur
   un lecteur réseau. "Annuler" arrête immédiatement ; ce qui est déjà supprimé
   le reste.
4. "Afficher le journal" ouvre le journal de la suppression.

Fichiers en lecture seule :
  Par défaut, les fichiers en lecture seule (p. ex. dans .git\objects) ne sont
  PAS supprimés définitivement. Ils restent avec leurs dossiers ; l'entrée est
  "partielle" (ce n'est pas une erreur) et le journal cite chacun d'eux. Pour
  les supprimer aussi : Outils > "Supprimer les fichiers en lecture seule
  (retirer la protection)" (mémorisé) ou /readonly en ligne de commande. Cela ne
  concerne pas le déplacement vers la Corbeille, d'où tout peut être restauré.

Préréglages (*.fdel) pour les suppressions récurrentes :
  "Fichier > Enregistrer le préréglage" enregistre la liste avec le mode, les
  threads, les relances et "fermer la fenêtre". Le dernier préréglage utilisé
  réapparaît au démarrage normal suivant (pas lors d'un appel depuis le menu
  contextuel de l'Explorateur). Les caractères génériques comme D:\Temp\*.tmp
  sont autorisés ; les entrées absentes lors d'une exécution ultérieure sont
  ignorées.
  Exécution automatique (p. ex. Planificateur de tâches Windows ; "Outils >
  Copier la commande pour le Planificateur de tâches" place la commande dans le
  presse-papiers) :
    HS-fDel.exe "D:\Préréglages\Nettoyage.fdel" /yes /silent   (sans fenêtre)
    HS-FastDelete.exe "D:\Préréglages\Nettoyage.fdel" /auto    (avec fenêtre)
  Les exécutions automatiques ne posent pas de question ; les éléments situés
  sur des lecteurs réseau ne sont supprimés que si le préréglage indique
  "définitivement".

Journal :
  Après chaque suppression, un journal est créé (entrées, résultat, début, fin,
  durée, erreurs, fichiers en lecture seule) dans
  %LOCALAPPDATA%\HubeSoft\HS-FastDelete\Protokolle
  Les 200 derniers journaux sont conservés.

Dans l'Explorateur (clic droit) :
  À l'installation (ou dans le programme via "Outils > Ajouter au menu
  contextuel de l'Explorateur"), "Supprimer avec HS-FastDelete" apparaît dans le
  menu contextuel des fichiers et des dossiers. Sous Windows 11, l'entrée se
  trouve sous "Afficher plus d'options" (ou Maj+F10). La fenêtre s'ouvre avec
  tous les éléments sélectionnés.

Ligne de commande (sans fenêtre, pour les scripts) :
  HS-fDel.exe <chemin> [<chemin> ...] [/recycle | /permanent] [/yes]
              [/parallel:<n>] [/silent]
  HS-fDel.exe <préréglage.fdel> [/yes] [/silent]
  HS-fDel.exe /contextmenu:on | /contextmenu:off
  Autres commutateurs : /readonly (supprimer aussi les fichiers en lecture
  seule), /retry:<n> (après des erreurs, jusqu'à n passes supplémentaires,
  0-100), /save:<fichier.fdel> (créer un préréglage sans supprimer), /nolog,
  /lang:de|en|es|fr (langue pour cet appel).
  Les commutateurs allemands des versions précédentes (/endgueltig, /ja,
  /ruhig, /papierkorb, /schreibschutz, /wiederholen, /speichern,
  /keinprotokoll, /kontextmenue:ein|aus) restent reconnus.
  Exemples :
    HS-fDel.exe "D:\Projets\ancien"                (vers la Corbeille)
    HS-fDel.exe D:\Build\obj D:\Build\bin /permanent /yes
  Codes de sortie : 0 = sans erreur, 1 = avec erreurs, 2 = annulé,
                    3 = appel, chemin ou mode non valide.
  Aide complète : HS-fDel.exe /?

Pourquoi si rapide ?
  - Chaque dossier n'est ouvert et lu qu'une fois ; les fichiers sont supprimés
    par rapport à ce dossier : Windows n'a pas à résoudre le chemin complet
    pour chaque fichier.
  - Plusieurs threads suppriment en même temps dans des dossiers différents.
  - Pas de long comptage préalable comme dans l'Explorateur.
  - Corbeille : l'élément est renommé directement sur le lecteur vers la
    Corbeille (comme le fait Windows) ; "Restaurer" fonctionne comme d'habitude.

Sécurité :
  - Les liens (jonctions, liens symboliques) sont supprimés uniquement en tant
    que liens ; leur cible reste intacte.
  - Les lecteurs, les partages, le dossier Windows, les dossiers des programmes
    et le profil utilisateur avec ses dossiers principaux ne sont pas supprimés.
  - Si un élément ne tient pas dans la Corbeille, Windows pose la question au
    lieu de le supprimer définitivement sans prévenir.

Remarques
---------
- Menu "Apparence" : "Système" (par défaut) suit le réglage de Windows pour le
  mode clair ou sombre ; sinon "Clair" ou "Sombre". Le choix est enregistré dans
  %APPDATA%\HubeSoft\HS-FastDelete\einstellungen.ini
- Le mode, le nombre de threads et les relances sont enregistrés dans le même
  fichier.
- Clavier : Alt affiche les touches d'accès ; Tab change de champ.
- Accessibilité : la police suit le réglage "Taille du texte" de Windows (au
  moins 10 pt), tous les textes respectent le contraste minimal de WCAG 2.1 AA
  et les messages d'état sont annoncés aux lecteurs d'écran. Un thème à
  contraste élevé de Windows est appliqué automatiquement.

Licence
-------
HS-FastDelete : licence MIT, Copyright (c) 2026 HubeSoft (voir LICENSE.txt).

Page du programme : https://hubesoft.de/projekte/hs-fastdelete/
Description : https://github.com/Kassi65/HS-FastDelete/blob/main/README.fr.md

Versions
--------
1.5.0  Les préréglages (.fdel) utilisent désormais des clés anglaises (Mode,
       Close, Retries). Les préréglages à clés allemandes s'ouvrent toujours ;
       les versions antérieures à 1.5 ne comprennent pas les nouvelles clés et
       utiliseraient la Corbeille.
1.4.0  Multilingue : français, allemand, anglais et espagnol dans la fenêtre, la
       ligne de commande, les journaux et l'installation ; menu "Langue",
       commutateur /lang.
1.3.0  Ligne de commande avec des commutateurs anglais (/permanent, /yes,
       /silent, /recycle, /readonly, /retry, /save, /nolog,
       /contextmenu:on|off) ; les commutateurs allemands restent valables.
1.2.1  Menu Aide : page du programme sur hubesoft.de et description sur GitHub ;
       correction d'une touche d'accès en double dans le menu Aide.
1.2.0  Par défaut, les fichiers en lecture seule ne sont pas supprimés
       définitivement et figurent dans le journal ; suppression via Outils ou
       /readonly (aussi sur un NAS FRITZ!Box et d'autres serveurs Samba).
       Nouvelle option "Relancer" : jusqu'à 100 passes supplémentaires après des
       erreurs.
1.1.1  Correction d'un plantage avec "Retirer la sélection" ; les fichiers
       choisis directement comptent leur taille lors d'une suppression
       définitive.
1.1.0  La confirmation avant suppression définitive peut être désactivée
       (Outils, mémorisé).
1.0.0  Première version.
