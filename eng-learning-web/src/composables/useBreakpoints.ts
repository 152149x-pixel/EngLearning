import { ref, onMounted, onUnmounted } from 'vue';

export function useBreakpoints() {
  const isMobile = ref(window.innerWidth < 768);
  const isTablet = ref(window.innerWidth >= 768 && window.innerWidth < 1024);
  const isDesktop = ref(window.innerWidth >= 1024);

  const updateBreakpoints = () => {
    isMobile.value = window.innerWidth < 768;
    isTablet.value = window.innerWidth >= 768 && window.innerWidth < 1024;
    isDesktop.value = window.innerWidth >= 1024;
  };

  onMounted(() => {
    window.addEventListener('resize', updateBreakpoints);
  });

  onUnmounted(() => {
    window.removeEventListener('resize', updateBreakpoints);
  });

  return {
    isMobile,
    isTablet,
    isDesktop
  };
}
