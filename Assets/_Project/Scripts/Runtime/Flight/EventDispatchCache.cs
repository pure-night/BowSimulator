using System;

namespace BowSimulator.Flight
{
    /// <summary>
    /// 필드형 이벤트의 비공개 백킹 필드를 보존하면서도 프레임·발사당 GetInvocationList 할당 없이
    /// 진행 중 통지의 세대/종료·구독 철회를 구독자별로 재확인하기 위한 캐시 유틸리티.
    /// </summary>
    internal static class EventDispatchCache
    {
        public static Delegate[] Resolve(Delegate current, ref Delegate cachedKey, ref Delegate[] cachedList)
        {
            if (current == null)
            {
                cachedKey = null;
                cachedList = null;
                return null;
            }

            if (ReferenceEquals(current, cachedKey) && cachedList != null)
            {
                return cachedList;
            }

            cachedKey = current;
            cachedList = current.GetInvocationList();
            return cachedList;
        }

        public static bool HasHandler(Delegate current, Delegate target, ref Delegate cachedKey, ref Delegate[] cachedList)
        {
            if (current == null || target == null)
            {
                return false;
            }

            Delegate[] list = Resolve(current, ref cachedKey, ref cachedList);
            if (list == null)
            {
                return false;
            }

            for (int i = 0; i < list.Length; i++)
            {
                if (ReferenceEquals(list[i], target) || list[i].Equals(target))
                {
                    return true;
                }
            }

            return false;
        }

        public static void Clear(ref Delegate cachedKey, ref Delegate[] cachedList)
        {
            cachedKey = null;
            cachedList = null;
        }
    }
}
