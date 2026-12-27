using System;
using System.Collections.Generic;

namespace MakeupSort.Runtime
{
    /// <summary>已经付款、还没向商店确认的一笔交易。没确认的交易会在下次启动时重新下发。</summary>
    public sealed class PaidOrder
    {
        readonly Action confirm;

        public PaidOrder(string productId, string transactionId, Action confirm)
        {
            ProductId = productId;
            TransactionId = transactionId;
            this.confirm = confirm;
        }

        public string ProductId { get; }

        public string TransactionId { get; }

        /// <summary>告诉商店已经发货。只能在金币落盘之后调用。</summary>
        public void Confirm() => confirm();
    }

    /// <summary>商店的回调，都在主线程。</summary>
    public interface ICoinStoreListener
    {
        /// <summary>商品 ID 到本地价格。可能只有一部分商品。</summary>
        void OnPrices(IReadOnlyDictionary<string, string> prices);

        void OnPricesUnavailable(string reason);

        /// <summary>付款成功，包括上次没确认而重新下发的。</summary>
        void OnPaid(PaidOrder order);

        /// <summary>等待家长等人批准，还没付款。</summary>
        void OnDeferred(string productId);

        void OnFailed(string productId, bool cancelled, string reason);
    }

    /// <summary>平台商店。正式实现是 UnityCoinStore，测试里换成假的。</summary>
    public interface ICoinStore : IDisposable
    {
        void Connect(IReadOnlyList<string> productIds, ICoinStoreListener listener);

        /// <summary>还没取到价格时再取一次。</summary>
        void Refresh();

        void Buy(string productId);
    }
}
