using System;
using System.Collections.Generic;

namespace Repositories.Models
{
    public class PagedResult<T>
    {
        #region Variable Declaration

        public List<T> Data { get; set; } = new List<T>();

        public int Total { get; set; }

        public int Page { get; set; }

        public int PageSize { get; set; }

        #endregion

        #region Common

        public PagedResult()
        {
        }

        public PagedResult(List<T> data, int total, int page, int pageSize)
        {
            Data = data;
            Total = total;
            Page = page;
            PageSize = pageSize;
        }

        #endregion
    }
}