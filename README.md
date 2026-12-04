# MarketCode

Simulateur économique en C# / .NET 10. Le moteur fait évoluer le marché ; **votre code décide seul de ce que fait l'entreprise**.

## Démarrage

```powershell
dotnet build MarketCode.sln
dotnet run --project Company.Player
dotnet test tests/Simulation.Engine.Tests
```

La solution contient deux projets : [Simulation.Engine](./Simulation.Engine), bibliothèque indépendante de la console, et [Company.Player](./Company.Player), votre application. Le projet de tests xUnit est séparé de la solution pour conserver ces deux projets. [Program.cs](./Company.Player/Program.cs) ne contient que l'interface d'observation et de contrôle ; vous pouvez la modifier ou la remplacer librement.

La console démarre l'horloge. Utilisez `etat` pour voir la caisse, le stock, les commandes ouvertes et les livraisons, et `marche` pour consulter les produits et les offres. `pause`, `reprise`, `vitesse 10`, `reset` et `quitter` pilotent la session. La console ne déclenche aucune transaction.

## API C#

Importez l'espace de noms `Simulation.Engine`. Toutes les heures sont virtuelles, comptées à partir de zéro, et tous les montants sont des `decimal` en euros.

| API | Comportement |
| --- | --- |
| `new EconomicSimulation(demandSeed: 42)` | Démarre en pause avec 10 000 €, aucun stock et aucune commande. La graine détermine les caractéristiques des commandes, pas leurs identifiants. |
| `Market.Products`, `Suppliers`, `Customers`, `Offers` | Catalogue en lecture seule. Une offre précise le prix unitaire, le coût fixe du transport et le délai. Les identifiants textuels sont sensibles à la casse. |
| `GetSnapshot()` | Copie en lecture seule : heure, pause, vitesse, caisse, stock disponible par produit, commandes ouvertes et expéditions en cours. Un produit absent du stock vaut zéro. Relisez l'état pour obtenir les changements. |
| `Buy(supplierId, productId, quantity)` | Débite le prix unitaire × quantité plus le transport. Le stock n'augmente qu'à la réception. |
| `Sell(orderId)` | Expédie une commande entière. Retire immédiatement les marchandises du stock et débite le transport ; le paiement du client est encaissé à l'arrivée. |
| `RunAsync(cancellationToken)` | Lance l'unique boucle d'horloge sans bloquer l'appelant. Conservez la tâche ; annulez le jeton et attendez la tâche à l'arrêt (`OperationCanceledException`). Une seconde boucle simultanée est refusée. |
| `Pause()`, `Resume()` | Gèlent ou réactivent la progression automatique. Il reste possible d'appeler les méthodes de transaction en pause. |
| `SetSpeed(hoursPerSecond)` | De 1 à 100 heures virtuelles par battement d'une seconde réelle ; hors plage, lève `ArgumentOutOfRangeException`. |
| `Advance(hours)` | Avance immédiatement et traite chaque heure intermédiaire. Exige une simulation en pause et un nombre d'heures strictement positif. Utile sans boucle temps réel. |
| `Reset()` | Restaure l'état initial, y compris la graine et la vitesse 1. Efface commandes, stock et livraisons. Une boucle déjà active reste en attente de `Resume()`. |

`Buy` et `Sell` renvoient un `TransactionResult`. Si `Succeeded` vaut `true`, `Shipment` décrit la livraison planifiée. Sinon, `Shipment` vaut `null` et `Error` indique le motif :

| Erreur | Signification |
| --- | --- |
| `InvalidQuantity` | Quantité demandée inférieure ou égale à zéro. |
| `UnknownOffer` | Aucune offre pour ce couple fournisseur-produit. |
| `InsufficientFunds` | La caisse ne couvre pas le montant immédiatement exigible. |
| `InsufficientStock` | Le stock disponible ne couvre pas toute la commande. |
| `OrderNotOpen` | Identifiant inconnu, commande expirée ou déjà expédiée. |
| `DeliveryTooLate` | L'arrivée serait postérieure à l'échéance ; une arrivée exactement à l'échéance est acceptée. |

Un refus ne change rien : il n'y a ni achat partiel, ni emprunt, ni nouvelle tentative automatique. Chaque transaction est validée au moment de l'appel, même si l'état a changé depuis votre dernière lecture.

## Règles du scénario initial

- Trois produits et deux fournisseurs ; les offres restent disponibles aux prix affichés, sans quota fournisseur.
- Une commande est générée toutes les trois heures virtuelles. Une commande non expédiée disparaît après son échéance.
- Les livraisons acceptées arrivent aux heures prévues. Aucun transport n'est déclenché sans appel explicite à `Buy` ou `Sell`.
- L'état est en mémoire ; l'API expose les commandes ouvertes et les livraisons en cours, pas d'historique.

Le catalogue et la génération des commandes sont isolés dans [Market.cs](./Simulation.Engine/Market.cs). Les opérations économiques et la progression horaire sont dans [EconomicSimulation.cs](./Simulation.Engine/EconomicSimulation.cs), indépendamment de la console. Vous n'avez aucune interface à implémenter ni architecture imposée côté entreprise.
