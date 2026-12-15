# Guide : Écrire des Tests dans SmartBar

Ce guide t'explique comment écrire tes propres tests en utilisant le code du projet comme exemples concrets.

---

## Table des matières

1. [Les 3 couches de tests](#1-les-3-couches-de-tests)
2. [Anatomie d'un test xUnit](#2-anatomie-dun-test-xunit)
3. [Couche 1 — Tests unitaires Domain](#3-couche-1--tests-unitaires-domain)
4. [Couche 2 — Tests unitaires Application (avec mocks)](#4-couche-2--tests-unitaires-application-avec-mocks)
5. [Couche 3 — Tests d'intégration](#5-couche-3--tests-dintégration)
6. [Comment nommer ses tests](#6-comment-nommer-ses-tests)
7. [Quoi tester et quoi ne pas tester](#7-quoi-tester-et-quoi-ne-pas-tester)
8. [Commandes utiles](#8-commandes-utiles)
9. [Checklist pour écrire un nouveau test](#9-checklist-pour-écrire-un-nouveau-test)

---

## 1. Les 3 couches de tests

```
┌─────────────────────────────────────────────────────────┐
│  SmartBar.Domain.Tests          ← Tests UNITAIRES       │
│  Zéro dépendance externe                                │
│  On teste : la logique métier pure                      │
│  Vitesse : instantané (~100ms pour 47 tests)            │
├─────────────────────────────────────────────────────────┤
│  SmartBar.Application.Tests     ← Tests UNITAIRES       │
│  Dépendances : mocks (NSubstitute)                      │
│  On teste : validators, handlers isolés                 │
│  Vitesse : rapide (~300ms)                              │
├─────────────────────────────────────────────────────────┤
│  SmartBar.Application.IntegrationTests ← INTÉGRATION    │
│  Dépendances : vraie DB (SQLite in-memory)              │
│  On teste : workflows complets bout en bout             │
│  Vitesse : plus lent (~2-3s)                            │
└─────────────────────────────────────────────────────────┘
```

**Règle simple :**
- Logique métier → Domain.Tests
- Validation de commandes → Application.Tests
- Workflow complet (plusieurs handlers enchaînés + DB) → IntegrationTests

---

## 2. Anatomie d'un test xUnit

Chaque test suit le pattern **Arrange → Act → Assert** (AAA) :

```csharp
[Fact]                                          // ← Attribut qui dit "ceci est un test"
public void Add_SameCurrency_ReturnsSum()       // ← Nom du test
{
    // ARRANGE — on prépare les données
    var a = new Money(1000);
    var b = new Money(2000);

    // ACT — on exécute l'action qu'on veut tester
    var result = a + b;

    // ASSERT — on vérifie le résultat
    Assert.Equal(3000m, result.Amount);
}
```

### Les assertions les plus utilisées

```csharp
// Vérifier une valeur
Assert.Equal(expected, actual);       // valeur attendue == valeur obtenue
Assert.NotEqual(unexpected, actual);

// Vérifier un booléen
Assert.True(condition);
Assert.False(condition);

// Vérifier null
Assert.NotNull(obj);
Assert.Null(obj);

// Vérifier une collection
Assert.Empty(list);
Assert.Single(list);                  // exactement 1 élément
Assert.Contains(list, item => item.Name == "test");

// Vérifier qu'une exception est levée
Assert.Throws<ArgumentException>(() => new Money(-1));

// Version async
await Assert.ThrowsAsync<InvalidOperationException>(
    () => handler.Handle(command, CancellationToken.None));
```

---

## 3. Couche 1 — Tests unitaires Domain

### Principe

On teste les entités du Domain **directement**, sans base de données, sans mock.
C'est le test le plus simple à écrire.

### Exemple commenté : MoneyTests

```csharp
// Fichier : tests/SmartBar.Domain.Tests/Features/Catalog/ValueObjects/MoneyTests.cs

using SmartBar.Domain.Features.Catalog.ValueObjects;   // ← On importe la classe à tester

namespace SmartBar.Domain.Tests.Features.Catalog.ValueObjects;
//       ↑ Le namespace miroir le chemin dans le projet source

public class MoneyTests    // ← Convention : NomDeLaClasse + "Tests"
{
    // ───── TEST 1 : le cas normal (happy path) ─────

    [Fact]
    public void Constructor_ValidAmount_CreatesMoney()
    {
        // ARRANGE + ACT : on crée l'objet
        var money = new Money(1000);

        // ASSERT : on vérifie que les propriétés sont correctes
        Assert.Equal(1000m, money.Amount);
        Assert.Equal("MGA", money.Currency);    // devise par défaut
    }

    // ───── TEST 2 : le cas d'erreur ─────

    [Fact]
    public void Constructor_NegativeAmount_Throws()
    {
        // On vérifie qu'un montant négatif lève une exception
        // Pas besoin de variable — le test c'est juste "est-ce que ça plante ?"
        Assert.Throws<ArgumentException>(() => new Money(-1));
    }

    // ───── TEST 3 : opérateur arithmétique ─────

    [Fact]
    public void Add_DifferentCurrency_Throws()
    {
        // ARRANGE
        var mga = new Money(1000, "MGA");
        var eur = new Money(2000, "EUR");

        // ACT + ASSERT : additionner deux devises différentes doit planter
        Assert.Throws<InvalidOperationException>(() => mga + eur);
    }
}
```

### Exemple commenté : PurchaseOrderTests (state machine)

C'est le test le plus intéressant — il vérifie les **transitions d'état** :

```csharp
// Fichier : tests/SmartBar.Domain.Tests/Features/Purchasing/Entities/PurchaseOrderTests.cs

public class PurchaseOrderTests
{
    // ───── HELPER ─────
    // On crée une méthode utilitaire pour ne pas répéter le code d'initialisation.
    // Les Guid.NewGuid() c'est juste pour remplir les paramètres obligatoires —
    // on s'en fiche de leur valeur dans ces tests.

    private static PurchaseOrder CreateOrder() =>
        PurchaseOrder.Create(Guid.NewGuid(), DateTime.UtcNow, Guid.NewGuid());

    // ───── ÉTAT INITIAL ─────

    [Fact]
    public void Create_ReturnsOrderWithPendingStatus()
    {
        var order = CreateOrder();

        // Un nouvel order commence à Pending avec tout à zéro
        Assert.Equal(PurchaseStatus.Pending, order.Status);
        Assert.Equal(0m, order.TotalAmount.Amount);
        Assert.Empty(order.Lines);
    }

    // ───── RECALCUL AUTOMATIQUE ─────

    [Fact]
    public void AddLine_RecalculatesTotal()
    {
        var order = CreateOrder();

        // ACT : on ajoute une ligne de 10 pièces à 500 Ar
        order.AddLine(Guid.NewGuid(), 10, UnitOfMeasure.Piece, new Money(500));

        // ASSERT : le total doit être recalculé automatiquement
        Assert.Equal(5000m, order.TotalAmount.Amount);  // 10 × 500
        Assert.Equal(5000m, order.RemainingAmount.Amount);
        Assert.Single(order.Lines);
    }

    // ───── TRANSITION D'ÉTAT : Pending → PartiallyPaid → Paid ─────

    [Fact]
    public void AddPayment_PartialPayment_SetsPartiallyPaid()
    {
        // ARRANGE : order avec 10,000 Ar de total
        var order = CreateOrder();
        order.AddLine(Guid.NewGuid(), 10, UnitOfMeasure.Piece, new Money(1000));

        // ACT : on paie 5,000 sur 10,000
        order.AddPayment(new Money(5000), PaymentMethod.Cash, DateTime.UtcNow);

        // ASSERT : le statut passe à PartiallyPaid
        Assert.Equal(PurchaseStatus.PartiallyPaid, order.Status);
        Assert.Equal(5000m, order.RemainingAmount.Amount);
    }

    // ───── RÈGLE MÉTIER : on ne peut pas payer plus que le reste ─────

    [Fact]
    public void AddPayment_ExceedsRemaining_Throws()
    {
        var order = CreateOrder();
        order.AddLine(Guid.NewGuid(), 10, UnitOfMeasure.Piece, new Money(1000));
        // Total = 10,000

        // Essayer de payer 20,000 sur 10,000 → exception
        Assert.Throws<InvalidOperationException>(() =>
            order.AddPayment(new Money(20000), PaymentMethod.Cash, DateTime.UtcNow));
    }

    // ───── RÈGLE MÉTIER : annulation seulement si Pending ─────

    [Fact]
    public void Cancel_PartiallyPaidOrder_Throws()
    {
        var order = CreateOrder();
        order.AddLine(Guid.NewGuid(), 10, UnitOfMeasure.Piece, new Money(1000));
        order.AddPayment(new Money(5000), PaymentMethod.Cash, DateTime.UtcNow);
        // Status = PartiallyPaid

        // On ne peut pas annuler un order déjà partiellement payé
        Assert.Throws<InvalidOperationException>(() => order.Cancel());
    }
}
```

### Comment écrire tes propres tests Domain

**Étape 1 :** Regarde la classe à tester. Identifie :
- Les validations dans `Create()` / constructeur (les `Guard.Against`, les `if (...) throw`)
- Les méthodes qui changent l'état (transitions)
- Les calculs (formules, recalculs)

**Étape 2 :** Pour chaque comportement, écris 2 tests minimum :
- Le cas qui marche (happy path)
- Le cas qui doit échouer (exception attendue)

**Étape 3 :** Crée le fichier dans le dossier miroir :
```
src/SmartBar.Domain/Features/Catalog/Entities/Product.cs
                          ↓ miroir ↓
tests/SmartBar.Domain.Tests/Features/Catalog/Entities/ProductTests.cs
```

---

## 4. Couche 2 — Tests unitaires Application (avec mocks)

### C'est quoi un mock ?

Un **mock** est un faux objet qui simule un vrai. On l'utilise quand le code à tester
dépend d'une interface (comme `IApplicationDbContext`) mais qu'on ne veut pas
utiliser une vraie base de données.

```
Code réel :   Handler → IApplicationDbContext → PostgreSQL
Test unitaire : Handler → IApplicationDbContext (MOCK) → données en mémoire
```

### Pourquoi des mocks ?

Les validators utilisent `IApplicationDbContext` pour des requêtes async
(ex: vérifier qu'un nom est unique avec `AnyAsync`). Sans mock, il faudrait
une vraie DB → ce serait un test d'intégration, pas un test unitaire.

### Exemple commenté : CreateCategoryValidatorTests

```csharp
// Fichier : tests/SmartBar.Application.Tests/Features/Catalog/Commands/CreateCategoryValidatorTests.cs

public class CreateCategoryValidatorTests
{
    // On déclare nos dépendances
    private readonly IApplicationDbContext _context;
    private readonly CreateCategoryCommandValidator _validator;

    // ───── CONSTRUCTEUR = Setup qui s'exécute avant CHAQUE test ─────

    public CreateCategoryValidatorTests()
    {
        // Substitute.For<T>() crée un FAUX IApplicationDbContext
        // Ce faux objet ne fait rien par défaut — il retourne null/0/vide partout
        _context = Substitute.For<IApplicationDbContext>();

        // On passe le faux context au validator (il ne sait pas que c'est un faux)
        _validator = new CreateCategoryCommandValidator(_context);
    }

    // ───── HELPER : simuler des catégories existantes en base ─────

    private void SetupExistingCategories(params string[] names)
    {
        // On crée une liste de catégories en mémoire
        var categories = names.Select(n => Category.Create(n)).AsQueryable();

        // On crée un faux DbSet qui se comporte comme un vrai
        // (supporte les requêtes LINQ async comme AnyAsync, ToListAsync...)
        var dbSet = Substitute.For<DbSet<Category>, IQueryable<Category>,
                                   IAsyncEnumerable<Category>>();

        // On branche le faux DbSet sur notre liste en mémoire
        // TestAsyncQueryProvider permet à EF Core d'utiliser AnyAsync dessus
        ((IQueryable<Category>)dbSet).Provider
            .Returns(new TestAsyncQueryProvider<Category>(categories.Provider));
        ((IQueryable<Category>)dbSet).Expression.Returns(categories.Expression);
        ((IQueryable<Category>)dbSet).ElementType.Returns(categories.ElementType);
        ((IQueryable<Category>)dbSet).GetEnumerator()
            .Returns(categories.GetEnumerator());

        // Quand le validator accède à _context.Categories, il reçoit notre faux DbSet
        _context.Categories.Returns(dbSet);
    }

    // ───── TEST : nom vide ─────

    [Fact]
    public async Task Validate_EmptyName_Fails()
    {
        SetupExistingCategories();   // DB vide (aucune catégorie existante)

        var command = new CreateCategoryCommand { Name = "", Description = null };

        // On appelle le validator
        var result = await _validator.ValidateAsync(command);

        // Il doit échouer avec une erreur sur "Name"
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == "Name");
    }

    // ───── TEST : nom dupliqué (c'est ÇA qu'on a besoin du mock) ─────

    [Fact]
    public async Task Validate_DuplicateName_Fails()
    {
        // On simule une catégorie "Boissons" déjà en base
        SetupExistingCategories("Boissons");

        // On essaie de créer une autre "Boissons"
        var command = new CreateCategoryCommand { Name = "Boissons" };

        var result = await _validator.ValidateAsync(command);

        // Le validator doit refuser avec le code "Unique"
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.ErrorCode == "Unique");
    }

    // ───── TEST : commande valide (happy path) ─────

    [Fact]
    public async Task Validate_ValidCommand_Succeeds()
    {
        SetupExistingCategories();   // DB vide → pas de conflit de nom

        var command = new CreateCategoryCommand
            { Name = "Boissons", Description = "Drinks" };

        var result = await _validator.ValidateAsync(command);

        Assert.True(result.IsValid);   // Aucune erreur
    }
}
```

### Le boilerplate du mock DbSet

Le bloc `SetupExistingCategories` est verbeux. C'est du **code utilitaire** que tu
copies une fois et réutilises. Le pattern est toujours le même :

```csharp
// 1. Créer les données en mémoire
var data = maListe.AsQueryable();

// 2. Créer un faux DbSet
var dbSet = Substitute.For<DbSet<MonType>, IQueryable<MonType>,
                           IAsyncEnumerable<MonType>>();

// 3. Brancher les 4 propriétés IQueryable
((IQueryable<MonType>)dbSet).Provider
    .Returns(new TestAsyncQueryProvider<MonType>(data.Provider));
((IQueryable<MonType>)dbSet).Expression.Returns(data.Expression);
((IQueryable<MonType>)dbSet).ElementType.Returns(data.ElementType);
((IQueryable<MonType>)dbSet).GetEnumerator().Returns(data.GetEnumerator());

// 4. Brancher sur le context
_context.MaTable.Returns(dbSet);
```

Tu n'as pas besoin de comprendre le détail de `TestAsyncQueryProvider` — c'est un
adaptateur technique qui fait croire à EF Core qu'il parle à une vraie base.
Copie-le tel quel.

---

## 5. Couche 3 — Tests d'intégration

### Principe

On teste un **workflow métier complet** avec une **vraie base de données** (SQLite
en mémoire). Contrairement aux mocks, ici EF Core exécute de vrais SQL, applique
les vraies configurations (OwnsOne, HasMany...), et les données persistent entre
les appels.

### Quand écrire un test d'intégration ?

**Seulement quand le test vérifie l'interaction entre plusieurs parties :**
- Plusieurs handlers enchaînés
- Transitions d'état persistées et relues
- Configurations EF Core complexes (OwnsOne, shadow FK, cascade)

**Pas pour :**
- Tester qu'un `SaveChanges` fonctionne (c'est trivial)
- Tester de la validation (c'est un test unitaire)
- Tester de la logique métier (c'est un test Domain)

### L'infrastructure de test

```csharp
// ───── TestDatabase : crée une DB SQLite en mémoire ─────

public class TestDatabase : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly DbContextOptions<ApplicationDbContext> _options;

    public TestDatabase()
    {
        // SQLite in-memory : la DB existe tant que la connexion est ouverte
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        _options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(_connection)
            .Options;

        // EnsureCreated applique le schéma (toutes les configs EF) sans migration
        using var context = CreateContext();
        context.Database.EnsureCreated();
    }

    // Chaque appel retourne un NOUVEAU DbContext sur la MÊME base
    // → simule le comportement réel où chaque requête HTTP a son propre scope
    public ApplicationDbContext CreateContext() => new(_options);

    public void Dispose() => _connection.Dispose();
}

// ───── IntegrationTestBase : base pour tous les tests d'intégration ─────

public abstract class IntegrationTestBase : IDisposable
{
    protected readonly TestDatabase Database;    // la DB
    protected readonly ApplicationDbContext Context;  // un context par défaut
    protected readonly IUser User;               // un faux user (mock)

    protected IntegrationTestBase()
    {
        // Chaque test a sa propre DB → isolation totale entre tests
        Database = TestDatabase.CreateFresh();
        Context = Database.CreateContext();

        // On mock juste IUser car il ne dépend pas de la DB
        User = Substitute.For<IUser>();
        User.Id.Returns(Guid.NewGuid().ToString());
    }

    public void Dispose()
    {
        Context.Dispose();
        Database.Dispose();
    }
}
```

### Exemple commenté : PurchaseOrderWorkflowTests

```csharp
// Fichier : tests/SmartBar.Application.IntegrationTests/Features/Purchasing/
//           Commands/PurchaseOrderWorkflowTests.cs

public class PurchaseOrderWorkflowTests : IntegrationTestBase
                                        // ↑ hérite de la base → a Database, Context, User
{
    // ───── HELPERS : créer les données prérequises ─────
    // Chaque helper utilise son propre DbContext (using var ctx = Database.CreateContext())
    // pour simuler des requêtes HTTP séparées.

    private async Task<Guid> SeedSupplier()
    {
        using var ctx = Database.CreateContext();  // nouveau scope
        var handler = new CreateSupplierCommandHandler(ctx);
        return await handler.Handle(
            new CreateSupplierCommand { Name = "Fournisseur Test" },
            CancellationToken.None);
    }

    private async Task<Guid> SeedProduct()
    {
        using var ctx = Database.CreateContext();
        var handler = new CreateProductCommandHandler(ctx);
        return await handler.Handle(
            new CreateProductCommand
            {
                Name = $"Produit-{Guid.NewGuid():N}",  // nom unique
                Category = ProductCategory.Beverage,
                IsSellable = true, IsIngredient = false,
                SellingPrice = 3000, BaseUnit = UnitOfMeasure.Piece,
                LowStockThreshold = 5
            },
            CancellationToken.None);
    }

    // ───── LE VRAI TEST : workflow complet ─────

    [Fact]
    public async Task FullWorkflow_CreateOrder_AddLine_Pay_StatusTransitions()
    {
        // Prérequis
        var supplierId = await SeedSupplier();
        var productId = await SeedProduct();

        // ── ÉTAPE 1 : Créer un purchase order ──
        Guid orderId;
        {
            using var ctx = Database.CreateContext();   // scope frais
            var handler = new CreatePurchaseOrderCommandHandler(ctx, User);
            orderId = await handler.Handle(
                new CreatePurchaseOrderCommand
                    { SupplierId = supplierId, PurchaseDate = DateTime.UtcNow },
                CancellationToken.None);
        }
        // ↑ Le "using" ferme et dispose le DbContext ici
        //   Tout comme en prod, chaque handler a son propre scope

        // Vérification : relire depuis un NOUVEAU context (prouve que c'est persisté)
        {
            using var ctx = Database.CreateContext();
            var order = await ctx.PurchaseOrders.FirstAsync(o => o.Id == orderId);
            Assert.Equal(PurchaseStatus.Pending, order.Status);
        }

        // ── ÉTAPE 2 : Ajouter une ligne (10 × 1000 = 10,000 MGA) ──
        {
            using var ctx = Database.CreateContext();
            var handler = new AddPurchaseLineCommandHandler(ctx);
            await handler.Handle(
                new AddPurchaseLineCommand
                {
                    PurchaseOrderId = orderId, ProductId = productId,
                    Quantity = 10, Unit = UnitOfMeasure.Piece, UnitPrice = 1000
                },
                CancellationToken.None);
        }

        // Vérifier que le total est bien recalculé ET persisté
        {
            using var ctx = Database.CreateContext();
            var order = await ctx.PurchaseOrders
                .Include(o => o.Lines)     // charger les lignes
                .FirstAsync(o => o.Id == orderId);
            Assert.Equal(10000m, order.TotalAmount.Amount);
            Assert.Single(order.Lines);
        }

        // ── ÉTAPE 3 : Paiement partiel (5,000 / 10,000) ──
        {
            using var ctx = Database.CreateContext();
            var handler = new AddSupplierPaymentCommandHandler(ctx);
            await handler.Handle(
                new AddSupplierPaymentCommand
                {
                    PurchaseOrderId = orderId, Amount = 5000,
                    PaymentMethod = PaymentMethod.Cash, PaidAt = DateTime.UtcNow
                },
                CancellationToken.None);
        }

        {
            using var ctx = Database.CreateContext();
            var order = await ctx.PurchaseOrders.FirstAsync(o => o.Id == orderId);
            Assert.Equal(PurchaseStatus.PartiallyPaid, order.Status);
            Assert.Equal(5000m, order.RemainingAmount.Amount);
        }

        // ── ÉTAPE 4 : Paiement final (5,000 restants) ──
        {
            using var ctx = Database.CreateContext();
            var handler = new AddSupplierPaymentCommandHandler(ctx);
            await handler.Handle(
                new AddSupplierPaymentCommand
                {
                    PurchaseOrderId = orderId, Amount = 5000,
                    PaymentMethod = PaymentMethod.MobileMoney, PaidAt = DateTime.UtcNow
                },
                CancellationToken.None);
        }

        // Vérification finale
        {
            using var ctx = Database.CreateContext();
            var order = await ctx.PurchaseOrders.FirstAsync(o => o.Id == orderId);
            Assert.Equal(PurchaseStatus.Paid, order.Status);
            Assert.Equal(0m, order.RemainingAmount.Amount);
        }
    }
}
```

### Pourquoi `using var ctx = Database.CreateContext()` partout ?

En production, chaque requête HTTP crée un **nouveau DbContext** (via le DI scope).
Si on utilise le même context pour tout, le ChangeTracker garde tout en mémoire
et les tests passent même si le code oublie de faire `SaveChanges`.

En créant un nouveau context pour chaque opération, on reproduit le comportement
réel. Si un handler oublie `SaveChanges`, le context suivant ne verra pas les données
→ le test échoue → bug détecté.

---

## 6. Comment nommer ses tests

Convention utilisée : **Méthode_Scénario_Résultat**

```
AddPayment_ExceedsRemaining_Throws
│           │                 │
│           │                 └── Ce qui doit se passer
│           └── La condition / le scénario
└── La méthode testée
```

Exemples :
```
Create_ValidBeverage_Succeeds
Create_EmptyName_Throws
GetPriceAt_AfterNightTime_ReturnsNightPrice
Cancel_PartiallyPaidOrder_Throws
Validate_DuplicateName_Fails
ConvertToBaseUnit_WithConversion_AppliesFactor
FullWorkflow_CreateOrder_AddLine_Pay_StatusTransitions
```

---

## 7. Quoi tester et quoi ne pas tester

### Tester

| Quoi | Pourquoi | Couche |
|---|---|---|
| Validations dans `Create()` / `Update()` | Protège les invariants métier | Domain |
| Transitions d'état (Pending → Paid) | Documente la state machine | Domain |
| Calculs (recalcul total, FIFO, conversions) | Les maths ça se vérifie | Domain |
| Opérateurs de ValueObjects (Money +/-/*) | Logique non triviale | Domain |
| Validators avec règles async (unicité) | Testent le DB + les règles | Application |
| Validators avec règles conditionnelles | Branches multiples | Application |
| Workflows multi-étapes | Vérifient que tout tient ensemble | Intégration |

### Ne PAS tester

| Quoi | Pourquoi |
|---|---|
| Getters / setters | Rien à casser |
| `SaveChanges` suivi de `FindAsync` | Tu testes EF Core, pas ton code |
| Handlers CRUD simples (Create → Save → return Id) | Aucune logique, rien à casser |
| Le contenu des DTOs / mappers | Fragile et peu de valeur |
| Les configurations EF Core seules | Testées indirectement par les tests d'intégration |

### Règle d'or

> Si le test ne peut échouer que si quelqu'un supprime du code (pas s'il le modifie mal),
> alors le test ne sert à rien.

Exemples :
- `Assert.True(product.IsActive)` après `Create()` → ne peut échouer que si on supprime `IsActive = true` dans le factory → **inutile**
- `Assert.Throws(() => order.Cancel())` quand Status == PartiallyPaid → peut échouer si quelqu'un modifie la condition du guard → **utile**

---

## 8. Commandes utiles

```bash
# Lancer TOUS les tests
dotnet test

# Lancer un seul projet
dotnet test tests/SmartBar.Domain.Tests

# Lancer un seul fichier de tests (par nom de classe)
dotnet test --filter "PurchaseOrderTests"

# Lancer un seul test (par nom complet)
dotnet test --filter "AddPayment_ExceedsRemaining_Throws"

# Voir le détail (noms des tests)
dotnet test --verbosity normal

# Créer un nouveau projet de tests (si besoin un jour)
dotnet new xunit -n NomDuProjet -o tests/NomDuProjet --framework net10.0
dotnet sln add tests/NomDuProjet/NomDuProjet.csproj
dotnet add tests/NomDuProjet reference src/SmartBar.Domain/SmartBar.Domain.csproj
```

---

## 9. Checklist pour écrire un nouveau test

### Test unitaire Domain

1. Créer le fichier dans `tests/SmartBar.Domain.Tests/Features/{BoundedContext}/...`
2. Ajouter `using` vers la classe à tester
3. Écrire un helper `private static MonType Create...()` pour le setup
4. Pour chaque règle métier, écrire :
   - Un test happy path (ça marche)
   - Un test pour chaque cas d'erreur (ça plante comme attendu)
5. Lancer : `dotnet test tests/SmartBar.Domain.Tests`

### Test unitaire Application (validator)

1. Créer le fichier dans `tests/SmartBar.Application.Tests/Features/{BC}/Commands/`
2. Dans le constructeur : `_context = Substitute.For<IApplicationDbContext>()`
3. Écrire un helper `SetupExisting...()` qui simule des données en base
4. Copier le pattern du mock DbSet (les 4 lignes IQueryable + TestAsyncQueryProvider)
5. Tester chaque règle du validator
6. Lancer : `dotnet test tests/SmartBar.Application.Tests`

### Test d'intégration

1. Créer le fichier dans `tests/SmartBar.Application.IntegrationTests/Features/{BC}/...`
2. Hériter de `IntegrationTestBase`
3. Écrire des helpers `SeedXxx()` pour les données prérequises
4. **Utiliser `using var ctx = Database.CreateContext()` pour chaque opération**
5. Vérifier après chaque étape avec un nouveau context
6. Lancer : `dotnet test tests/SmartBar.Application.IntegrationTests`
