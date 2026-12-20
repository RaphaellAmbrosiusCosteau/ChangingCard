using System.Runtime.CompilerServices;

// Тесты правил боя меняют состояние сторон напрямую (например, задают энергию),
// чтобы проверять отдельные правила без долгой подготовки партии.
[assembly: InternalsVisibleTo("ChangingCard.Battle.Tests")]
