using System.Collections.ObjectModel;
using System.Windows;

namespace AkariOS.Framework.Collections;

/// <summary>
/// An <see cref="ObservableCollection{T}"/> that loads pages of items on demand:
/// call <see cref="LoadMoreItemsAsync"/> while <see cref="HasMoreItems"/> is true.
/// </summary>
public class IncrementalLoadingCollection<T> : ObservableCollection<T>
{
    private readonly Func<CancellationToken, uint, Task<IEnumerable<T>>> _loadMore;
    private readonly uint _pageSize;
    private readonly CancellationTokenSource _cts = new();
    private bool _isLoading;
    private bool _hasMoreItems = true;

    public IncrementalLoadingCollection(
        Func<CancellationToken, uint, Task<IEnumerable<T>>> loadMore,
        uint pageSize = 20)
    {
        _loadMore = loadMore ?? throw new ArgumentNullException(nameof(loadMore));
        _pageSize = pageSize > 0 ? pageSize : throw new ArgumentOutOfRangeException(nameof(pageSize));
    }

    public bool HasMoreItems => _hasMoreItems;

    public async Task<LoadMoreItemsResult> LoadMoreItemsAsync(uint count)
    {
        if (_isLoading || !_hasMoreItems)
        {
            return new LoadMoreItemsResult { Count = 0 };
        }

        _isLoading = true;
        try
        {
            var items = await _loadMore(_cts.Token, _pageSize);
            var list = items as IList<T> ?? items?.ToList();
            if (list is null || list.Count == 0)
            {
                _hasMoreItems = false;
                return new LoadMoreItemsResult { Count = 0 };
            }

            foreach (var item in list)
            {
                Add(item);
            }

            return new LoadMoreItemsResult { Count = (uint)list.Count };
        }
        catch (OperationCanceledException)
        {
            return new LoadMoreItemsResult { Count = 0 };
        }
        finally
        {
            _isLoading = false;
        }
    }

    public void Reset()
    {
        _hasMoreItems = true;
        Clear();
    }

    public void StopLoading() => _hasMoreItems = false;

    protected override void ClearItems()
    {
        base.ClearItems();
        _cts.Cancel();
    }
}

public struct LoadMoreItemsResult
{
    public uint Count;
}
