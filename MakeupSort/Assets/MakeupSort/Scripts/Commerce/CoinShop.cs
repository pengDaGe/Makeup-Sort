using System;
using System.Collections.Generic;
using System.Linq;
using MakeupSort.Core;
using UnityEngine;

namespace MakeupSort.Runtime
{
    public enum ShopState
    {
        Loading,
        Ready,

        /// <summary>一个价格都没取到。</summary>
        Unavailable
    }

    /// <summary>要告诉玩家的购买结果。取消不提示，不在这里。</summary>
    public enum PurchaseNotice
    {
        Added,

        /// <summary>之前付过款的这次才到账，例如闪退后补发，或家长刚批准。</summary>
        Arrived,

        Pending,
        Failed,

        /// <summary>付了款但存档没写成，金币稍后再发。</summary>
        Delayed
    }

    /// <summary>
    /// 金币包的购买流程：先入账落盘，再向商店确认，顺序不能反。
    /// 没存成就不确认，商店下次启动会重新下发；同一笔交易的编号相同，只会入账一次。
    /// </summary>
    public sealed class CoinShop : ICoinStoreListener, IDisposable
    {
        readonly PlayerSave save;
        readonly ICoinStore store;
        readonly Analytics analytics;
        readonly Dictionary<string, string> prices = new Dictionary<string, string>();
        readonly List<PaidOrder> unsaved = new List<PaidOrder>();
        string buying;

        public CoinShop(PlayerSave save, ICoinStore store, Analytics analytics)
        {
            this.save = save;
            this.store = store;
            this.analytics = analytics;
        }

        public IReadOnlyList<CoinPack> Packs => save.Economy.CoinPacks;

        public ShopState State { get; private set; } = ShopState.Loading;

        /// <summary>有一笔购买在等结果。</summary>
        public bool IsBusy => buying != null;

        /// <summary>价格或忙碌状态变了。</summary>
        public event Action Changed;

        /// <summary>一笔购买有了结果。第二个参数是金币数量。</summary>
        public event Action<PurchaseNotice, long> Finished;

        /// <summary>商店返回的本地价格，没取到时为 null。</summary>
        public string GetPrice(string productId) => prices.TryGetValue(productId, out var price) ? price : null;

        public void Connect() => store.Connect(Packs.Select(pack => pack.Id).ToArray(), this);

        /// <summary>打开商店页或回到前台时调用：重试没存成的金币，没有价格就再取一次。</summary>
        public void Refresh()
        {
            foreach (var order in unsaved.ToArray())
            {
                if (TryDeliver(order, out var credited))
                {
                    unsaved.Remove(order);
                    Announce(order, PurchaseNotice.Arrived, credited);
                }
            }

            if (State == ShopState.Unavailable)
            {
                State = ShopState.Loading;
                Changed?.Invoke();
                store.Refresh();
            }
        }

        public void Buy(CoinPack pack)
        {
            if (IsBusy || GetPrice(pack.Id) == null)
            {
                return;
            }

            buying = pack.Id;
            Changed?.Invoke();
            store.Buy(pack.Id);
        }

        public void Dispose() => store.Dispose();

        void ICoinStoreListener.OnPrices(IReadOnlyDictionary<string, string> found)
        {
            foreach (var entry in found)
            {
                prices[entry.Key] = entry.Value;
            }

            State = prices.Count > 0 ? ShopState.Ready : ShopState.Unavailable;
            Changed?.Invoke();
        }

        void ICoinStoreListener.OnPricesUnavailable(string reason)
        {
            Debug.LogWarning($"没取到金币包价格：{reason}");
            State = prices.Count > 0 ? ShopState.Ready : ShopState.Unavailable;
            Changed?.Invoke();
        }

        void ICoinStoreListener.OnPaid(PaidOrder order)
        {
            var notice = StopWaiting(order.ProductId) ? PurchaseNotice.Added : PurchaseNotice.Arrived;
            if (FindPack(order.ProductId) == null || string.IsNullOrEmpty(order.TransactionId))
            {
                // 不认识就不确认，留给以后认识它的版本发放。
                Debug.LogWarning($"无法发放的交易：商品 {order.ProductId}，编号 {order.TransactionId}");
                if (notice == PurchaseNotice.Added)
                {
                    Finished?.Invoke(PurchaseNotice.Failed, 0);
                }
            }
            else if (TryDeliver(order, out var credited))
            {
                Announce(order, notice, credited);
            }
            else
            {
                unsaved.Add(order);
                Finished?.Invoke(PurchaseNotice.Delayed, FindPack(order.ProductId).Coins);
            }

            Changed?.Invoke();
        }

        void ICoinStoreListener.OnDeferred(string productId)
        {
            StopWaiting(productId);
            Finished?.Invoke(PurchaseNotice.Pending, 0);
            Changed?.Invoke();
        }

        void ICoinStoreListener.OnFailed(string productId, bool cancelled, string reason)
        {
            StopWaiting(productId);
            Debug.LogWarning($"购买{(cancelled ? "取消" : "失败")}：{productId} {reason}");
            analytics.Track(cancelled ? AnalyticsEvents.PurchaseCancel : AnalyticsEvents.PurchaseFail, ("product", productId));
            if (!cancelled)
            {
                Finished?.Invoke(PurchaseNotice.Failed, 0);
            }

            Changed?.Invoke();
        }

        bool TryDeliver(PaidOrder order, out long credited)
        {
            if (!save.TryAddPurchase(order.TransactionId, FindPack(order.ProductId).Coins, out credited))
            {
                return false;
            }

            order.Confirm();
            return true;
        }

        /// <summary>重复下发的交易金币早已到账，不再提示。</summary>
        void Announce(PaidOrder order, PurchaseNotice notice, long credited)
        {
            if (credited > 0)
            {
                analytics.Track(AnalyticsEvents.PurchaseSuccess, ("product", order.ProductId));
                Finished?.Invoke(notice, credited);
            }
        }

        /// <summary>这个结果是不是玩家刚点的那一笔。</summary>
        bool StopWaiting(string productId)
        {
            // 失败回调偶尔不带商品，一次只有一笔在等，也算它的结果。
            if (buying == null || (productId != null && productId != buying))
            {
                return false;
            }

            buying = null;
            return true;
        }

        CoinPack FindPack(string productId) => Packs.FirstOrDefault(pack => pack.Id == productId);
    }
}
