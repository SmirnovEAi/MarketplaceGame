using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using MarketGame;

public sealed class MarketTests
{
    private readonly MarketRules rules = new MarketRules();

    [Test] public void FormulaMatchesControl()
    {
        Assert.That(rules.Next(3,1,3,4), Is.EqualTo(3.4).Within(1e-9));
        Assert.That(rules.Next(3,73.0/150,0,2), Is.EqualTo(2.792).Within(1e-9));
    }

    [Test] public void EmptyDayKeepsReviewSignal()
    {
        Assert.That(rules.Next(3,.5,0,0), Is.EqualTo(3));
        Assert.Throws<ArgumentOutOfRangeException>(()=>rules.Next(3,.5,2,1));
    }

    [Test] public void AnalyzerCountsUniqueWords()
    {
        CollectionAssert.AreEqual(new[]{"большое"},rules.Missing("Полотенце","ХЛОПОК, хлопок, кухня"));
        Assert.That(rules.Missing("Полотенце","хлопковый").Length, Is.EqualTo(3));
    }

    [Test, Category("PostgreSQL")]
    public void EmbeddedClusterSurvivesRestart()
    {
        if(Application.platform!=RuntimePlatform.OSXEditor ||
           !SystemInfo.processorType.ToLowerInvariant().Contains("apple"))
            Assert.Ignore("Требуется редактор macOS на Apple Silicon.");
        string root=Path.Combine(Path.GetTempPath(),"market-test-"+Guid.NewGuid().ToString("N"));
        string assets=Path.Combine(Application.streamingAssetsPath,"Market");
        try
        {
            using(var db=new EmbeddedPostgres(assets,root))
            {
                db.Start();
                var repo=new ShopRepository(db,rules);
                Assert.That(repo.Load().cards[0].category, Is.EqualTo("Полотенце"));
                Assert.That(repo.ReadCard(2), Is.EqualTo("хлопок"));
                repo.Edit(1,"хлопок 'кухня'\nбольшое");
                var state=repo.Load();
                Assert.That(state.cards.Length,Is.EqualTo(50));
                repo.CloseDay(state);
                Assert.That(repo.OldestPending().day,Is.EqualTo(1));
                db.Sql("UPDATE card SET category='?????????' WHERE id IN (1,2); " +
                       "UPDATE card SET description='??????' WHERE id=2;");
            }
            using(var db=new EmbeddedPostgres(assets,root))
            {
                db.Start();
                var repo=new ShopRepository(db,rules);
                Assert.That(repo.ReadCard(1),Is.EqualTo("хлопок 'кухня'\nбольшое"));
                Assert.That(repo.Load().cards[0].category,Is.EqualTo("Полотенце"));
                Assert.That(repo.ReadCard(2),Is.EqualTo("хлопок"));
                Assert.That(repo.Load().day,Is.EqualTo(1));
                repo.Acknowledge(1);
                Assert.That(repo.OldestPending(),Is.Null);
            }
        }
        finally { if(Directory.Exists(root)) Directory.Delete(root,true); }
    }
}
