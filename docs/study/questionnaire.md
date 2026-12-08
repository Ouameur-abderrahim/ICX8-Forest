# Collecte pilote — version 0.3.0

Le questionnaire est transcrit depuis « Classifications des articles (1).pdf », pages 1–2, fourni le 8 décembre 2026. A1–A5, les trois questions d’expérience préalable, B1–B7 et les deux réponses libres sont intégrés dans le site. Les liens Google Forms du PDF ne sont pas utilisés pour enregistrer les réponses.

## Parcours

1. Le facilitateur choisit G1, G2 ou G3.
2. Le visiteur saisit son nom, répond au questionnaire avant et enregistre. Un UUID et un code lisible sont créés. Une ligne apparaît immédiatement dans la collecte.
3. Le site charge Unity avec la condition choisie. Les mesures conservent le même identifiant.
4. À la fin (y compris une interruption enregistrée), le bouton principal ouvre le questionnaire après. Le nom et le code du visiteur sont affichés.
5. L’enregistrement du questionnaire après complète la même ligne et ouvre le tableau de bord.

Le tableau permet de reprendre une visite non terminée ou un questionnaire après manquant. Recharger une visite en cours recommence ses mesures avec le même identifiant ; le questionnaire avant reste conservé. Un questionnaire après enregistré ne peut pas être soumis une seconde fois. Les anciens résultats restent lisibles avec le statut « Ancien résultat ».

## Calculs

- Score de confiance après : moyenne arithmétique des sept items B1–B7, uniquement si les sept réponses valent un entier de 1 à 5. Indicateur descriptif de test, sans revendication de validation psychométrique.
- A5 : confiance générale avant, affichée séparément ; aucune différence automatique avec B1–B7, car les construits ne sont pas identiques.
- Moyenne par question : réponses disponibles et valides ; chaque effectif `n` est affiché.
- Durée et sorties de zone : uniquement les visites avec une date de fin, interrompues incluses.
- Taux de sortie trouvée : sorties trouvées divisées par le nombre de visites avec une date de fin.
- Calculateur : moyenne, médiane, somme, minimum ou maximum sur les lignes filtrées, valeurs manquantes exclues. Une sélection sans données affiche « — », jamais un zéro inventé.
- Comparaisons par groupe et exports : même sélection que la liste. Les simulations sont exclues par défaut ; ouvrir la fiche d’une simulation les rend visibles.

## Adaptations et limites

Le PDF annonce un questionnaire anonyme. À la demande du responsable du projet, le site collecte le nom : l’interface annonce donc des réponses nominatives. Le nom n’est pas utilisé comme identifiant, afin de distinguer homonymes et visites répétées.

Le PDF donne une échelle d’accord commune à A1–A5, bien que A1–A4 soient formulées en fréquence, attitude, disposition et état d’esprit. Cette échelle et ces formulations ont été conservées. Elles méritent une clarification du responsable du protocole avant une étude définitive. Les deux questions d’usage et de VR gardent leurs propres bornes. Toutes les réponses sont requises sauf le commentaire final et le contexte d’interaction lorsque la réponse est « non ».

La collecte reste dans le `localStorage` du navigateur sur ce poste et cette origine. Elle n’est pas synchronisée entre appareils et ne constitue pas un tableau de bord serveur protégé par connexion. Exporter le CSV ou le JSON après chaque séance. Effacer les données du navigateur supprime cette collecte. Les exports contiennent le nom, les réponses, les dates, les mesures et la version du questionnaire ; les cellules CSV neutralisent les formules.

## Vérification

`npm test` couvre notamment le lien avant/visite/après, les champs obligatoires, les bornes, le refus d’une deuxième soumission après, la persistance, les statistiques et les exports. `npm run site:sync` actualise `web-dist` et vérifie l’intégrité des fichiers publiables sans recompiler Unity.

Recette manuelle : ouvrir `index.html?simulate=1`, remplir le questionnaire avant, arrêter le chronomètre, remplir le questionnaire après, vérifier la fiche, filtrer la liste puis exporter. Vérifier également l’affichage mobile et le parcours Unity réel. La vérification visuelle automatisée n’a pas pu être réalisée dans la session de développement, car le contrôle du navigateur était indisponible.
