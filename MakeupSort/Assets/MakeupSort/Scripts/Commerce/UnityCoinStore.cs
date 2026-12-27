using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Purchasing;

namespace MakeupSort.Runtime
{
    /// <summary>
    /// com.unity.purchasing 的接入。真机上是 App Store，编辑器里是 SDK 自带的假商店，会弹出 Buy / Cancel。
    /// 只做转接，入账和提示都在 CoinShop。
    /// </summary>
    public sealed class UnityCoinStore : ICoinStore
    {
        readonly string storeName = UnityIAPServices.GetDefaultStore();
        PurchasingController controller;
        List<ProductDefinition> definitions;
        ICoinStoreListener listener;
        bool connected;

        public void Connect(IReadOnlyList<string> productIds, ICoinStoreListener storeListener)
        {
            listener = storeListener;
            definitions = productIds.Select(id => new ProductDefinition(id, ProductType.Consumable)).ToList();
            controller = new PurchasingController(storeName);

            // 上次没确认的交易可能一连上就下发，所以先订阅再连接。
            controller.OnStoreConnected += HandleConnected;
            controller.OnStoreDisconnected += HandleDisconnected;
            controller.OnProductsFetched += HandleProducts;
            controller.OnProductsFetchFailed += HandleProductsFailed;
            controller.OnPurchasesFetched += HandlePurchases;
            controller.OnPurchasesFetchFailed += HandlePurchasesFailed;
            controller.OnPurchasePending += HandlePending;
            controller.OnPurchaseConfirmed += HandleConfirmed;
            controller.OnPurchaseFailed += HandleFailed;
            controller.OnPurchaseDeferred += HandleDeferred;
            controller.Connect();
        }

        public void Refresh()
        {
            if (connected)
            {
                controller.FetchProductsWithNoRetries(definitions, storeName);
            }
            else
            {
                controller.Connect();
            }
        }

        public void Buy(string productId)
        {
            var product = controller.GetProductById(productId, storeName);
            if (product == null)
            {
                listener.OnFailed(productId, false, "商品信息还没取到");
                return;
            }

            controller.PurchaseProduct(product);
        }

        /// <summary>SDK 的服务是静态的，编辑器里停止 Play 后仍在。不退订的话，旧存档会跟着入账。</summary>
        public void Dispose()
        {
            if (controller == null)
            {
                return;
            }

            controller.OnStoreConnected -= HandleConnected;
            controller.OnStoreDisconnected -= HandleDisconnected;
            controller.OnProductsFetched -= HandleProducts;
            controller.OnProductsFetchFailed -= HandleProductsFailed;
            controller.OnPurchasesFetched -= HandlePurchases;
            controller.OnPurchasesFetchFailed -= HandlePurchasesFailed;
            controller.OnPurchasePending -= HandlePending;
            controller.OnPurchaseConfirmed -= HandleConfirmed;
            controller.OnPurchaseFailed -= HandleFailed;
            controller.OnPurchaseDeferred -= HandleDeferred;
            controller = null;
        }

        void HandleConnected(string store)
        {
            connected = true;
            controller.FetchProductsWithNoRetries(definitions, storeName);
        }

        void HandleDisconnected(string store, StoreConnectionFailureDescription failure)
        {
            connected = false;
            listener.OnPricesUnavailable(failure.Message);
        }

        void HandleProducts(string store, List<Product> products)
        {
            listener.OnPrices(products.ToDictionary(p => p.definition.id, p => p.metadata.localizedPriceString));
            controller.FetchPurchases(storeName);
        }

        void HandleProductsFailed(string store, ProductFetchFailed failure)
        {
            listener.OnPricesUnavailable(failure.FailureReason.ToString());

            // 取不到价格也要补发已经付过款的交易。
            controller.FetchPurchases(storeName);
        }

        // 没确认的交易由 SDK 转到 OnPurchasePending，这里没有别的要做。
        void HandlePurchases(string store, Orders orders)
        {
        }

        void HandlePurchasesFailed(string store, PurchasesFetchFailureDescription failure) =>
            Debug.LogWarning($"查询未完成的交易失败：{failure.FailureReason} {failure.Message}");

        void HandlePending(string store, PendingOrder order) =>
            listener.OnPaid(new PaidOrder(GetProductId(order), order.Info.TransactionID, () => controller?.ConfirmPurchase(order)));

        void HandleConfirmed(string store, Order order)
        {
            if (order is FailedOrder failed)
            {
                // 金币已经入账。这笔交易下次启动会再来一次，编号相同，不会重复发。
                Debug.LogWarning($"确认交易失败，留到下次启动：{failed.FailureReason} {failed.Details}");
            }
        }

        void HandleFailed(string store, FailedOrder order) =>
            listener.OnFailed(GetProductId(order), order.FailureReason == PurchaseFailureReason.UserCancelled, $"{order.FailureReason} {order.Details}");

        void HandleDeferred(string store, DeferredOrder order) => listener.OnDeferred(GetProductId(order));

        static string GetProductId(Order order) => order.CartOrdered.Items().FirstOrDefault()?.Product.definition.id;
    }
}
